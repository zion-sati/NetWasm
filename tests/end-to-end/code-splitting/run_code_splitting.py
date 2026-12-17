#!/usr/bin/env python3
# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

"""Build the code-splitting fixture from a NetWasm package folder with and without
NetWasmCodeSplitting and run it under Node (docs/code-splitting.md).

Both builds print the same results. The split build's deployment holds one file per
piece, and Node reads a piece only when the program first uses it: a run that uses
no piece passes with every piece file deleted, a run that uses only "reports" passes
without the editor's, and a run whose piece is missing reports the failure and can
try again. The same command built as a WASI command stops with NW1024. The same code also runs as a Node.js JavaScript module (OutputType JsModule,
module/), which module/check.mjs drives through open(). The browser hosts are
browser-interop's "split", "command" and "worker" kinds.
"""

import argparse
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
from xml.sax.saxutils import escape

FIXTURE = Path(__file__).resolve().parent
SHARED = FIXTURE.parent / 'browser-interop' / 'shared' / 'Slice.cs'
TOOL_ENVIRONMENT = ['EMSDK', 'EMSDK_ROOT', 'EMSDK_NODE', 'NETWASM_EMSDK_ROOT', 'NETWASM_NODE_MODULES_ROOT',
                    'NETWASM_NODE_PATH', 'NETWASM_WASM_LD_PATH', 'NETWASM_WASM_OPT_PATH', 'NETWASM_WASM_MERGE_PATH']


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--packages', type=Path, required=True, help='folder holding the NetWasm packages')
    parser.add_argument('--version', required=True, help='NetWasm package version to consume')
    parser.add_argument('--output', type=Path, required=True)
    parser.add_argument('--configuration', default='Release', choices=['Debug', 'Release'])
    parser.add_argument('--node', default=shutil.which('node'), help='Node.js, for the JavaScript module check')
    args = parser.parse_args()
    root = args.output.resolve()
    root.mkdir(parents=True, exist_ok=False)
    env = dict(os.environ, NUGET_PACKAGES=str(root / 'packages'), DOTNET_CLI_HOME=str(root / 'dotnet-home'),
               DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_CLI_UI_LANGUAGE='en-US', MSBUILDDISABLENODEREUSE='1')
    for key in TOOL_ENVIRONMENT:
        env.pop(key, None)
    sdk_version = subprocess.run(['dotnet', '--version'], cwd=root, env=env, check=True,
                                 capture_output=True, text=True).stdout.strip()
    summary = {'candidate': args.version, 'cells': {}}
    outputs = {}

    def prepare(variant):
        cell = root / variant / 'code-splitting'
        shutil.copytree(FIXTURE, cell, ignore=shutil.ignore_patterns('*.py', 'bin', 'obj'))
        shared = root / variant / 'browser-interop' / 'shared'
        shared.mkdir(parents=True)
        shutil.copyfile(SHARED, shared / SHARED.name)
        (cell / 'global.json').write_text(json.dumps({
            'sdk': {'version': sdk_version, 'rollForward': 'disable'},
            'msbuild-sdks': {'NetWasm.Sdk': args.version}}))
        (cell / 'NuGet.Config').write_text('<configuration><packageSources><clear/>'
            f'<add key="candidate" value="{escape(str(args.packages.resolve()), {chr(34): "&quot;"})}"/>'
            '<add key="nuget.org" value="https://api.nuget.org/v3/index.json"/>'
            '</packageSources></configuration>')
        return cell

    # The same command as a WASI command, which has no host to load pieces: the build stops with NW1024. The SDK passes
    # NetWasmCodeSplitting to nwc for every kind of project, and the compiler alone decides which hosts can split.
    cell = prepare('wasi')
    wasi = ['-p:NetWasmCodeSplitting=true', '-p:NetWasmRawWasm=false']
    restore = subprocess.run(['dotnet', 'restore', 'App.csproj', '--configfile', 'NuGet.Config', *wasi], cwd=cell,
                             env=env, capture_output=True, text=True)
    assert restore.returncode == 0, restore.stdout[-4000:]
    build = subprocess.run(['dotnet', 'build', 'App.csproj', '-c', args.configuration, '--no-restore',
                            '--disable-build-servers', *wasi], cwd=cell, env=env, capture_output=True, text=True)
    (cell / 'build.stdout').write_text(build.stdout)
    summary['cells']['wasi'] = {'build': build.returncode, 'NW1024': 'NW1024' in build.stdout}
    assert build.returncode != 0 and 'NW1024' in build.stdout, build.stdout[-4000:]

    for variant, split in [('split', 'true'), ('unsplit', 'false')]:
        cell = prepare(variant)
        properties = ['-p:NetWasmCodeSplitting=' + split]
        row = summary['cells'][variant] = {}

        def run(name, command, cell=cell, row=row):
            completed = subprocess.run(command, cwd=cell, env=env, capture_output=True, text=True)
            (cell / f'{name}.stdout').write_text(completed.stdout)
            (cell / f'{name}.stderr').write_text(completed.stderr)
            row[name] = completed.returncode
            if completed.returncode != 0:
                print(f'--- {variant} {name}', completed.stdout[-4000:], completed.stderr[-4000:], sep='\n')
            assert completed.returncode == 0, f'{variant}: {name} failed'
            return completed.stdout.splitlines()

        def program(name, mode):
            return run(name, ['dotnet', 'run', '--project', 'App.csproj', '-c', args.configuration,
                              '--no-build', '--no-restore', *properties, '--', mode])

        run('restore', ['dotnet', 'restore', 'App.csproj', '--configfile', 'NuGet.Config', *properties])
        run('build', ['dotnet', 'build', 'App.csproj', '-c', args.configuration, '--no-restore',
                      '--disable-build-servers', *properties])
        # dotnet run prepares the Node.js host, and prepares it again when it finds it changed; the checks that take
        # pieces out of the deployment run the command it computes, which uses the host as it is.
        lines = program('all', 'all')
        # As dotnet run --no-build evaluates it; the properties are the one JSON object the call prints.
        printed = '\n'.join(run('command', [
            'dotnet', 'msbuild', 'App.csproj', '-nologo', '-t:ComputeRunArguments', '-p:NoBuild=true',
            f'-p:Configuration={args.configuration}', *properties,
            '-getProperty:RunCommand', '-getProperty:RunArguments']))
        command = json.loads(printed[printed.index('{'):printed.rindex('}') + 1])['Properties']
        # Windows paths keep their backslashes: the arguments are quoted, not escaped.
        arguments = [quoted or bare for quoted, bare in re.findall(r'"([^"]*)"|(\S+)', command['RunArguments'])]
        deployment = Path(arguments[0]).parent

        def direct(name, mode):
            return run(name, [command['RunCommand'], *arguments, mode])

        manifest = json.loads((deployment / 'deployment.json').read_text())
        pieces = sorted(a['relativePath'] for a in manifest['artifacts'] if a['role'] == 'lazy-piece')
        row['pieces'] = {name: (deployment / name).stat().st_size for name in pieces}
        row['application'] = (deployment / 'NodeSplit.wasm').stat().st_size
        assert pieces == (['NodeSplit.editor.lazy.wasm', 'NodeSplit.reports.lazy.wasm'] if split == 'true' else [])
        assert lines[0] == f'split={split.capitalize()}', lines
        outputs[variant] = lines[1:]
        if split == 'true':
            # A piece is read when the program first uses it, not before.
            (deployment / 'NodeSplit.editor.lazy.wasm').unlink()
            assert direct('reports-only', 'reports')[1:] == outputs[variant][:2]
            (deployment / 'NodeSplit.reports.lazy.wasm').unlink()
            assert direct('main-only', 'main')[1:] == outputs[variant][:1]
            missing = direct('missing', 'missing')[2:]
            assert len(missing) == 2 and all(line.startswith('attempt ') for line in missing), missing
        # The Node.js JavaScript module host: the same code through open().
        run('module-restore', ['dotnet', 'restore', 'module/App.csproj', '--configfile', 'NuGet.Config', *properties])
        run('module-publish', ['dotnet', 'publish', 'module/App.csproj', '-c', args.configuration, '--no-restore',
                               '--disable-build-servers', *properties])
        published = next((cell / 'module' / 'bin' / args.configuration).glob('*/publish'))
        assert run('module-check', [args.node, 'module/check.mjs', str(published), split]) == ['passed']
    summary['sameOutput'] = outputs['split'] == outputs['unsplit']
    summary['output'] = outputs['split']
    (root / 'summary.json').write_text(json.dumps(summary, indent=2))
    print(json.dumps(summary, indent=2))
    assert summary['sameOutput'], outputs
    expected = ['main=135',
                'area=16;describe=report Quarterly 2026;perimeter=16;scaled=13;fail=4:report 4;boxes=10000;guard=9;made=1',
                'area=16;describe=report Quarterly 2026;perimeter=16;scaled=14;fail=4:report 4;boxes=10000;guard=9;made=2',
                'editor=217,305']
    assert outputs['split'] == expected, outputs['split']


if __name__ == '__main__':
    sys.exit(main())
