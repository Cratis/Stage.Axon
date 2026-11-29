// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { spawnSync } from 'node:child_process';
import { mkdtempSync, rmSync, symlinkSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { compare, main } from './cli-version-guard.mjs';

const property = (name, value) => `<${name} Condition="'$(${name})' == ''">${value}</${name}>`;
const binding = (id, name) => `<PackageVersion Include="${id}" Version="$(${name})" />`;
const stage = binding('Cratis.Stage.Contracts', 'StageVersion');
const screenplay = binding('Cratis.Screenplay', 'ScreenplayVersion');
const sibling = binding('Cratis.Screenplay.CanonicalCorpus', 'ScreenplayVersion');
const props = (version = '7.1.0') => `<Project><PropertyGroup>
${property('StageVersion', version)}
${property('ScreenplayVersion', '0.0.0')}
</PropertyGroup><ItemGroup>
${stage}
${screenplay}
</ItemGroup></Project>`;

for (const version of ['', '7.1', '7.1.0 ', '7.1.0+meta', '7.1.0--1', '7.1.0-a..1', '2147483648.0.0', '1.2147483648.0', '1.0.2147483648']) {
    test(`rejects version outside the grammar: ${version}`, () => assert.throws(() => compare(props(version), props())));
}
for (const [local, cli, status] of [
    ['07.1.0', '7.01.0', 'equal'], ['999999999.0.0-a', '99.9.9', 'ahead'], ['7.10.0', '7.9.99', 'ahead'],
    ['7.1.2', '7.1.11', 'behind'], ['7.1.0-alpha', '7.1.0-Zeta', 'mismatch'], ['7.1.0-a', '7.1.0-A', 'mismatch'],
    ['7.1.0', '7.1.0-1', 'mismatch'], ['7.1.0-rc.1', '7.1.0', 'mismatch'], ['7.1.0-2147483648', '7.1.0-2147483648', 'equal']
]) test(`${local} vs ${cli}: ${status}`, () => {
    const result = compare(props(local), props(cli));
    assert.equal(result.pairs[0].status, status);
    assert.equal(result.ok, ['equal', 'ahead'].includes(status));
});

for (const side of ['local', 'cli']) {
    const check = text => side === 'local' ? compare(text, props()) : compare(props(), text);
    for (const [name, mutation] of [
        ['missing binding', text => text.replace(stage, '')],
        ['missing property', text => text.replace(property('StageVersion', '7.1.0'), '')],
        ['duplicate case-variant property', text => text.replace('</PropertyGroup>', '<stageversion>1.0.0</stageversion>\n</PropertyGroup>')],
        ['duplicate case-variant binding', text => text.replace(stage, `${stage}\n${stage.replace('Cratis.Stage.Contracts', 'cratis.stage.contracts')}`)],
        ['quoted metadata', text => text.replace(stage, `<PackageVersion Include="Cratis.Stage.Contracts" Metadata='Version="$(StageVersion)"' Version="1.0.0" />`)],
        ['grouped update', text => text.replace(stage, `${stage}\n<PackageVersion Update="Other;Cratis.Stage.Contracts" Version="1.0.0" />`)],
        ['version override', text => text.replace(stage, stage.replace('Version=', 'VersionOverride='))],
        ['conditional group', text => text.replace('<ItemGroup>', '<ItemGroup Condition="false">')],
        ['unexpected property condition', text => text.replace("'$(StageVersion)' == ''", 'false')],
        ['unlisted consumer', text => text.replace(stage, `${stage}\n${binding('Other', 'StageVersion')}`)],
        ['guarded property function', text => text.replace(stage, `${stage}\n${binding('Other', 'StageVersion.Trim()')}`)],
        ['unrelated property function', text => text.replace(stage, `${stage}\n${binding('Other', 'OtherVersion.Trim()')}`)],
        ['nested property', text => text.replace(stage, `${stage}\n${binding('Other', '$(Name)')}`)],
        ['computed alias', text => text.replace('</PropertyGroup>', '<Alias>$(Name.Substring(1))</Alias>\n</PropertyGroup>')],
        ['guarded alias', text => text.replace('</PropertyGroup>', '<Alias>$(stageversion)</Alias>\n</PropertyGroup>')],
        ['guarded attribute', text => text.replace('</PropertyGroup>', '<Alias Condition="$(StageVersion.Trim())">1.0.0</Alias>\n</PropertyGroup>')],
        ['nonexact sibling', text => text.replace(stage, `${stage}\n${sibling.replace(' />', ' NoWarn="NU1" />')}`)],
        ['duplicate sibling', text => text.replace(stage, `${stage}\n${sibling}\n${sibling}`)]
    ]) test(`${side}: ${name} rejected`, () => assert.throws(() => check(mutation(props()))));
    test(`${side}: exact sibling and mixed-case package accepted`, () => assert.ok(check(props().replace(stage, `${stage.replace('Cratis.Stage.Contracts', 'CRATIS.Stage.Contracts')}\n${sibling}`)).ok));
}
for (const extra of [binding('Cratis.Screenplay.Mcp', 'ScreenplayVersion'), binding('Cratis.Stage.Rendering.Cratis', 'StageVersion')]) {
    test(`CLI-only sibling: ${extra}`, () => {
        const text = props().replace(stage, `${stage}\n${extra}`);
        assert.ok(compare(props(), text).ok);
        assert.throws(() => compare(text, props()));
    });
}

for (const mode of ['fetch throws', 'http error', 'invalid version', 'invalid argument', 'ahead', 'behind']) {
    test(`fixed output and exit status: ${mode}`, async t => {
        const hostile = '##[error]injected\n::warning::injected';
        const messages = [];
        for (const method of ['error', 'log']) t.mock.method(console, method, line => messages.push(line));
        t.mock.method(globalThis, 'fetch', async () => {
            if (mode === 'fetch throws') throw new Error(hostile);
            const xml = props(mode === 'invalid version' ? hostile : mode === 'behind' ? '999999999.0.0' : '0.0.0');
            return { status: mode === 'http error' ? 503 : 200, text: async () => xml };
        });
        const args = mode === 'invalid argument' ? [hostile] : ['--cli-props', `https://example.invalid/${hostile}`];
        assert.equal(await main(args), mode === 'ahead' ? 0 : 1);
        assert.ok(messages.length);
        assert.doesNotMatch(messages.join(''), /injected|example.invalid|\d+\.\d+\.\d+/);
        if (mode === 'ahead') assert.ok(messages.some(line => line.startsWith('::warning::')));
    });
}

for (const override of ['argument', 'environment']) {
    test(`symlink invocation fails on missing ${override} override`, t => {
        const dir = mkdtempSync(join(tmpdir(), 'cli-guard-'));
        t.after(() => rmSync(dir, { recursive: true, force: true }));
        const script = join(dir, 'guard.mjs');
        symlinkSync(new URL('./cli-version-guard.mjs', import.meta.url), script);
        const missing = join(dir, 'missing.props');
        const args = override === 'argument' ? ['--cli-props', missing] : [];
        const result = spawnSync(process.execPath, [script, ...args], {
            env: { ...process.env, CLI_PACKAGES_PROPS: override === 'environment' ? missing : 'Directory.Packages.props' }
        });
        assert.equal(result.status, 1);
    });
}
