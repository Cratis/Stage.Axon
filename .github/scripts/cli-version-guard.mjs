// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { existsSync, readFileSync, realpathSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const CLI_PROPS = 'https://raw.githubusercontent.com/Cratis/cli/main/Directory.Packages.props';
const PAIRS = [
    { packageName: 'Cratis.Stage.Contracts', property: 'StageVersion' },
    { packageName: 'Cratis.Screenplay', property: 'ScreenplayVersion' }
];

const MAX_NUMBER = 2147483647n;

// Escapes everything outside printable ASCII so untrusted text cannot start a workflow command or forge log lines.
export function safe(value, limit = 80) {
    const text = String(value);
    const clipped = text.length > limit ? `${text.slice(0, limit)}...` : text;
    return clipped.replace(/[^\x20-\x7E]/g, char => `\\u${char.charCodeAt(0).toString(16).padStart(4, '0')}`);
}

function parseVersion(version) {
    const match = /^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)(?:-([0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*))?(?:\+[0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*)?$/.exec(version);
    if (!match) throw new Error(`Unparseable semver: ${safe(version)}`);
    const core = match.slice(1, 4).map(BigInt);
    const prerelease = match[4] ? match[4].split('.') : [];
    // NuGet parses every numeric component as Int32 and rejects leading-zero numeric labels.
    const outOfRange = core.some(number => number > MAX_NUMBER) || prerelease.some(part => /^\d+$/.test(part) && BigInt(part) > MAX_NUMBER);
    if (outOfRange || prerelease.some(part => /^0\d+$/.test(part))) throw new Error(`Unparseable semver: ${safe(version)}`);
    return { core, prerelease };
}

// MSBuild property names and NuGet package ids are case-insensitive, so every match is too.
function elements(text, name) {
    return [...text.matchAll(new RegExp(`<${name}(?![\\w.-])[^>]*>`, 'gi'))];
}

export function readVersion(text, property) {
    const openings = elements(text, property);
    const match = new RegExp(`<${property}(?![\\w.-])[^>]*>([\\s\\S]*?)<\\/${property}\\s*>`, 'i').exec(text);
    if (openings.length !== 1 || !match || openings[0][0].endsWith('/>')) throw new Error(`Expected exactly one ${property} element`);
    const version = match[1].trim();
    try {
        parseVersion(version);
    } catch (error) {
        throw new Error(`${property}: ${error.message}`);
    }
    return version;
}

function order(left, right) {
    if (left === right) return 0;
    return left < right ? -1 : 1;
}

function compareIdentifier(left, right) {
    const leftNumeric = /^\d+$/.test(left);
    const rightNumeric = /^\d+$/.test(right);
    if (leftNumeric && rightNumeric) return order(BigInt(left), BigInt(right));
    if (leftNumeric !== rightNumeric) return leftNumeric ? -1 : 1;
    return order(left.toUpperCase(), right.toUpperCase());
}

function compareParts(left, right, comparator) {
    for (let index = 0; index < Math.max(left.length, right.length); index++) {
        if (left[index] === undefined) return -1;
        if (right[index] === undefined) return 1;
        const result = comparator(left[index], right[index]);
        if (result !== 0) return result;
    }
    return 0;
}

export function compareVersions(left, right) {
    const local = parseVersion(left);
    const cli = parseVersion(right);
    const coreOrder = compareParts(local.core, cli.core, order);
    if (coreOrder !== 0) return coreOrder;
    if (local.prerelease.length === 0 && cli.prerelease.length > 0) return 1;
    if (cli.prerelease.length === 0 && local.prerelease.length > 0) return -1;
    return compareParts(local.prerelease, cli.prerelease, compareIdentifier);
}

function checkPackageProperty(text, pair, side) {
    const packageName = pair.packageName.replaceAll('.', '\\.');
    const packages = [...text.matchAll(new RegExp(`<PackageVersion(?![\\w.-])[^>]*\\b(?:Include|Update)\\s*=\\s*(["'])${packageName}\\1[^>]*>`, 'gi'))];
    const versionAttribute = new RegExp(`\\bVersion\\s*=\\s*(["'])\\$\\(${pair.property}\\)\\1`, 'i');
    if (packages.length !== 1 || !versionAttribute.test(packages[0][0]) || /\bVersionOverride\s*=/i.test(packages[0][0])) {
        throw new Error(`${side} ${pair.packageName} must use Version="$(${pair.property})"`);
    }
}

function comparePair(localText, cliText, pair) {
    const localVersion = readVersion(localText, pair.property);
    const cliVersion = readVersion(cliText, pair.property);
    checkPackageProperty(localText, pair, 'Stage.Axon');
    checkPackageProperty(cliText, pair, 'Cratis/cli');
    const comparison = compareVersions(localVersion, cliVersion);
    let status = 'equal';
    if (comparison > 0) status = 'ahead';
    else if (comparison < 0) status = 'behind';
    return { ...pair, localVersion, cliVersion, status };
}

export function withoutComments(text) {
    return text.replace(/<!--[\s\S]*?-->/g, '');
}

export function compare(localText, cliText) {
    const [local, cli] = [withoutComments(localText), withoutComments(cliText)];
    const pairs = PAIRS.map(pair => comparePair(local, cli, pair));
    return { ok: pairs.every(pair => pair.status !== 'behind'), pairs };
}

async function readProps(source) {
    try {
        if (!/^https?:\/\//.test(source)) return readFileSync(source, 'utf8');
        const response = await fetch(source, { signal: AbortSignal.timeout(30000) });
        if (response.status !== 200) throw new Error(`HTTP ${response.status}`);
        return await response.text();
    } catch (error) {
        throw new Error(`Unable to read CLI packages props from ${source}: ${error.message}`);
    }
}

function reportPair(pair) {
    const prefix = `${pair.packageName}: Stage.Axon ${pair.property} ${pair.localVersion}`;
    const target = `Cratis/cli main ${pair.cliVersion}`;
    if (pair.status === 'equal') console.log(`${prefix} matches ${target}`);
    else if (pair.status === 'behind') {
        console.error(`${prefix} is behind ${target}`);
        console.error(`One-line bump: bump ${pair.property} in Directory.Packages.props to ${pair.cliVersion}`);
    } else {
        console.log(`::warning::${prefix} is ahead of ${target}. Cratis/cli main still pins ${pair.packageName} ${pair.cliVersion}; the CLI bump to ${pair.localVersion} is still owed.`);
    }
}

export async function main(args = process.argv.slice(2)) {
    try {
        let root = process.cwd();
        let source = process.env.CLI_PACKAGES_PROPS || CLI_PROPS;
        for (let index = 0; index < args.length; index++) {
            const arg = args[index];
            if (!['--root', '--cli-props'].includes(arg) || !args[index + 1] || args[index + 1].startsWith('--')) {
                throw new Error(`Unknown or incomplete argument: ${safe(arg)}`);
            }
            const value = args[++index];
            if (arg === '--root') root = resolve(value);
            else source = value;
        }
        const result = compare(readFileSync(join(root, 'Directory.Packages.props'), 'utf8'), await readProps(source));
        result.pairs.forEach(reportPair);
        return result.ok ? 0 : 1;
    } catch (error) {
        console.error(`CLI version guard failed: ${safe(error.message, 400)}`);
        return 1;
    }
}

if (process.argv[1] && existsSync(process.argv[1]) && realpathSync(process.argv[1]) === fileURLToPath(import.meta.url)) process.exitCode = await main();
