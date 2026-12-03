// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { readFileSync, realpathSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const CLI_PROPS = 'https://raw.githubusercontent.com/Cratis/cli/main/Directory.Packages.props';
// Only these per-file siblings may share a guarded property, once in the exact binding form.
const PAIRS = [
    { packageName: 'Cratis.Stage.Contracts', property: 'StageVersion', local: [], cli: ['Cratis.Stage.Rendering.Cratis', 'Cratis.Stage.Extensions'] },
    { packageName: 'Cratis.Screenplay', property: 'ScreenplayVersion', local: ['Cratis.Screenplay.CanonicalCorpus'], cli: ['Cratis.Screenplay.CanonicalCorpus', 'Cratis.Screenplay.Mcp'] }
];
const VERSION = /^([0-9]{1,9})\.([0-9]{1,9})\.([0-9]{1,9})(-[0-9A-Za-z]+(\.[0-9A-Za-z]+)*)?$/;

// This is a flat props format, not an MSBuild evaluator. Accept only unconditional groups
// with single-line entries and literal package selectors; no imports, nesting or indirection.
const PROJECT = /^(?:<\?xml version="1\.0" encoding="utf-8"\?>[ \t\r\n]*)?<Project(?: xmlns="http:\/\/schemas\.microsoft\.com\/developer\/msbuild\/2003")?>([\s\S]*)<\/Project>$/;
const GROUP = /<(PropertyGroup|ItemGroup)>([\s\S]*?)<\/\1>/g;
const PROPERTY = /^<([A-Za-z_]\w*)(?: Condition="'\$\(\1\)' == ''")?>([^<>&]*)<\/\1>$/;
const PACKAGE = /^<PackageVersion Include="[0-9A-Za-z_.-]+" Version="([^"<>&]*)"(?: NoWarn="[0-9A-Za-z,; ]+")? \/>$/;
const REFERENCE = /^\$\([A-Za-z_]\w*\)$/;
const BOOLEAN_PROPERTIES = ['ManagePackageVersionsCentrally', 'CentralPackageVersionOverrideEnabled'];
const stripWhitespace = text => text.replace(/^[ \t\r\n]+|[ \t\r\n]+$/g, '');

class GuardError extends Error {}

function entries(text, side) {
    const project = PROJECT.exec(stripWhitespace(text.replace(/^\uFEFF/, '').replace(/<!--(?:(?!--)[\s\S])*-->/g, '\n')));
    if (!project || stripWhitespace(project[1].replace(GROUP, ''))) throw new GuardError(`${side}: unsupported props structure`);
    return [...project[1].matchAll(GROUP)].flatMap(([, group, body]) => body.split(/\r\n?|\n/)
        .map(stripWhitespace).filter(Boolean).map(line => ({ group, line })));
}

function matchesBinding(line, id, property) {
    // Only the package id is case-insensitive; the rest of the form is literal.
    const match = /^<PackageVersion Include="([0-9A-Za-z_.-]+)" Version="\$\(([A-Za-z]+)\)" \/>$/.exec(line);
    return match?.[1].toLowerCase() === id.toLowerCase() && match[2] === property;
}

function readPin(records, side, { packageName, property, [side]: siblings }) {
    const ids = [packageName, ...siblings];
    const names = ids.map(name => name.replaceAll('.', '\\.')).join('|');
    const mention = new RegExp(`(?<![\\w.-])(?:${names})(?![\\w.-])|\\b${property}\\b`, 'i');
    const mentions = records.filter(({ line }) => mention.test(line));
    const fail = reason => { throw new GuardError(`${side} ${packageName} (${property}): ${reason}`); };
    const definitions = mentions.filter(({ group }) => group === 'PropertyGroup');
    if (definitions.length !== 1) fail('expected one version property');
    const used = new Set();
    for (const { line } of mentions.filter(({ group }) => group === 'ItemGroup')) {
        const id = ids.find(candidate => matchesBinding(line, candidate, property));
        if (!id || used.has(id)) fail('unsupported or duplicate binding');
        used.add(id);
    }
    if (!used.has(packageName)) fail('missing package binding');
    return literalVersion(definitions[0].line, property, fail);
}

function literalVersion(line, property, fail) {
    const opening = `<${property} Condition="'$(${property})' == ''">`;
    const closing = `</${property}>`;
    if (!line.startsWith(opening) || !line.endsWith(closing)) fail('unsupported version property');
    const text = line.slice(opening.length, -closing.length);
    const match = VERSION.exec(text);
    if (!match) fail('invalid version');
    return { text, core: match.slice(1, 4).map(Number), prerelease: Boolean(match[4]) };
}

function supportedEntry({ group, line }) {
    if (group === 'ItemGroup') {
        const value = PACKAGE.exec(line)?.[1];
        return VERSION.test(value) || REFERENCE.test(value);
    }
    const match = PROPERTY.exec(line);
    if (!match) return false;
    const [, name, value] = match;
    if (BOOLEAN_PROPERTIES.includes(name)) return value === 'true' || value === 'false';
    return VERSION.test(value) || REFERENCE.test(value);
}

function readPins(text, side) {
    const records = entries(text, side);
    const pins = PAIRS.map(pair => readPin(records, side, pair));
    if (!records.every(supportedEntry)) {
        throw new GuardError(`${side}: unsupported props entry`);
    }
    return pins;
}

function status(local, cli) {
    for (let index = 0; index < 3; index++) {
        if (local.core[index] !== cli.core[index]) return local.core[index] > cli.core[index] ? 'ahead' : 'behind';
    }
    return (local.prerelease || cli.prerelease) && local.text !== cli.text ? 'mismatch' : 'equal';
}

export function compare(localText, cliText) {
    const local = readPins(localText, 'local');
    const cli = readPins(cliText, 'cli');
    const pairs = PAIRS.map((pair, index) => ({
        ...pair, localVersion: local[index].text, cliVersion: cli[index].text, status: status(local[index], cli[index])
    }));
    return { ok: pairs.every(pair => pair.status === 'equal' || pair.status === 'ahead'), pairs };
}

async function readProps(source) {
    try {
        if (!/^https?:\/\//.test(source)) return readFileSync(source, 'utf8');
        const response = await fetch(source, { signal: AbortSignal.timeout(30000) });
        if (response.status === 200) return await response.text();
    } catch {
        // Paths, response details and exceptions may contain workflow commands.
    }
    throw new GuardError('Unable to read CLI packages props');
}

function reportPair({ packageName, property, status }) {
    const pin = `${packageName} (${property})`;
    if (status === 'equal') console.log(`${pin}: matches CLI main`);
    else if (status === 'ahead') console.log(`::warning::${pin}: ahead of CLI main; CLI bump owed`);
    else if (status === 'behind') console.error(`${pin}: behind CLI main`);
    else console.error(`${pin}: equal cores require identical prereleases`);
}

export async function main(args = process.argv.slice(2)) {
    try {
        let root = process.cwd();
        let source = process.env.CLI_PACKAGES_PROPS || CLI_PROPS;
        for (let index = 0; index < args.length; index += 2) {
            const [arg, value] = [args[index], args[index + 1]];
            if (!['--root', '--cli-props'].includes(arg) || !value || value.startsWith('--')) {
                throw new GuardError('Unknown or incomplete argument');
            }
            if (arg === '--root') root = resolve(value);
            else source = value;
        }
        let local;
        try {
            local = readFileSync(join(root, 'Directory.Packages.props'), 'utf8');
        } catch {
            throw new GuardError('Unable to read Stage.Axon packages props');
        }
        const result = compare(local, await readProps(source));
        result.pairs.forEach(reportPair);
        return result.ok ? 0 : 1;
    } catch (error) {
        console.error(`CLI version guard failed: ${error instanceof GuardError ? error.message : 'Unexpected guard failure'}`);
        return 1;
    }
}

if (process.argv[1] && realpathSync(process.argv[1]) === realpathSync(fileURLToPath(import.meta.url))) process.exitCode = await main();
