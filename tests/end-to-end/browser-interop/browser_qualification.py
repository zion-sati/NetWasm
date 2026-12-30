#!/usr/bin/env python3
# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

"""Publish the browser fixtures from a NetWasm package folder and run each in
Chromium, Firefox and WebKit.

Each fixture is copied into its own cell, restored from the package folder and
nuget.org, published, and driven by run-browser.mjs. A fixture may list build
variants in variants.json; each variant is a separate cell. --property sets an
MSBuild property for every cell, under any variant's own: CI's code-splitting
group runs the command and worker fixtures with NetWasmCodeSplitting on, which
its applications group runs with the default, off.

--install-browsers installs the browsers while the first cells are published.
"""

import argparse
import concurrent.futures
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import threading
import time
from xml.sax.saxutils import escape

ENG = Path(__file__).resolve().parents[3] / 'eng'
sys.path.insert(0, str(ENG))
from progress import Progress  # noqa: E402

FIXTURES = Path(__file__).resolve().parent
ISLANDS_SAMPLE = FIXTURES.parents[2] / 'samples' / 'code-splitting-islands'
KINDS = ['command', 'command-runs', 'worker', 'component', 'wit', 'page', 'hosts', 'behavior', 'timezone',
         'issue89-method-group', 'issue89-finalization', 'issue89-static-roots', 'split', 'islands', 'shim']
TOOL_ENVIRONMENT = ['EMSDK', 'EMSDK_ROOT', 'EMSDK_NODE', 'NETWASM_EMSDK_ROOT', 'NETWASM_NODE_MODULES_ROOT',
                    'NETWASM_NODE_PATH', 'NETWASM_WASM_LD_PATH', 'NETWASM_WASM_OPT_PATH', 'NETWASM_WASM_MERGE_PATH']


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def consumer_environment(root):
    """An isolated package cache and CLI home, with no maintainer tool overrides."""
    env = dict(os.environ, NUGET_PACKAGES=str(root / 'packages'), DOTNET_CLI_HOME=str(root / 'dotnet-home'),
               DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_CLI_UI_LANGUAGE='en-US', MSBUILDDISABLENODEREUSE='1')
    for key in TOOL_ENVIRONMENT:
        env.pop(key, None)
    return env


def variants(kind):
    # A fixture may build several variants, each a set of MSBuild properties.
    path = FIXTURES / kind / 'variants.json'
    return json.loads(path.read_text()).items() if path.exists() else [(None, {})]


def install_browsers(log):
    began = time.monotonic()
    with log.open('x') as out:
        code = subprocess.run([sys.executable, str(ENG / 'install-playwright-browsers.py')],
                              stdin=subprocess.DEVNULL, stdout=out, stderr=subprocess.STDOUT).returncode
    print(f'Browsers installed beside the cells: exit {code}, {time.monotonic() - began:.1f} s', flush=True)
    if code != 0:
        print(*log.read_text(encoding='utf-8', errors='replace').splitlines()[-80:], sep='\n', flush=True)
        raise AssertionError('The browsers could not be installed')


def run_cells(*, root, env, feed, version, sdk_version, node, kinds, profiles, collectors, summary, save,
              component_optimization=None, verify=None, properties=None, parallel=1, browsers=None):
    """Publishes and drives every kind, variant, collector and profile cell.

    verify, when given, is called as verify(cell, run, stage) before publishing
    ("verify-before") and after the browser run ("verify-after").

    parallel cells run at once. Only one of them at a time runs its app, in the browsers or in Node.js, so what the
    others do beside it is building.

    browsers, when given, is a future that ends once the browsers are installed, which a cell's browser run waits for.
    """
    if 'wit' in kinds:
        (root / 'global.json').write_text(json.dumps({'sdk': {'version': sdk_version, 'rollForward': 'disable'}}))
        with (root / 'template-install.stdout').open('x') as out, (root / 'template-install.stderr').open('x') as err:
            code = subprocess.run(['dotnet', 'new', 'install', str(feed / f'NetWasm.Templates.{version}.nupkg'),
                                   '--force'], cwd=root, env=env, stdout=out, stderr=err).returncode
        summary['templateInstall'] = code
        save()
        assert code == 0

    # Sources the page and the worker share, beside their cells as beside their folders here.
    shutil.copytree(FIXTURES / 'shared', root / 'shared', dirs_exist_ok=True)
    selected = [(kind, collector, variant, variant_properties, profile)
                for collector in collectors for kind in kinds
                for variant, variant_properties in variants(kind) for profile in profiles]
    # Each cell writes its own row, and the summary holds copies of them, so a save never reads what a cell is changing.
    rows = [None] * len(selected)
    summary_lock, template_lock, app_lock = threading.Lock(), threading.Lock(), threading.Lock()

    def keep(index, row):
        copy = json.loads(json.dumps(row))
        with summary_lock:
            rows[index] = copy
            summary['cells'] = [kept for kept in rows if kept is not None]
            save()

    progress = Progress(len(selected))

    def run_cell(index, kind, collector, variant, variant_properties, profile):
        began = time.monotonic()
        prefix = f'{collector.lower()}-' if collector else ''
        suffix = f'-{variant}' if variant else ''
        cell = root / f'{prefix}{kind}{suffix}-{profile.lower()}'
        selection = ['-p:NetWasmGarbageCollector=' + collector] if collector else []
        selection += [f'-p:{name}={value}' for name, value in (properties or {}).items()]
        selection += [f'-p:{name}={value}' for name, value in variant_properties.items()]
        if kind == 'wit':
            cell.mkdir()
            with template_lock, (cell / 'template-create.stdout').open('x') as out, \
                    (cell / 'template-create.stderr').open('x') as err:
                code = subprocess.run(['dotnet', 'new', 'netwasm-app', '-n', 'App', '-o', str(cell),
                                       '--worker', 'wit'], cwd=root, env=env, stdout=out, stderr=err).returncode
            assert code == 0
            for name in ['Program.cs', 'app.mjs']:
                shutil.copyfile(FIXTURES / kind / name, cell / name)
        else:
            shutil.copytree(FIXTURES / kind, cell)
        if kind == 'islands':
            # The islands sample's own C#: its exports and its islands.
            shutil.copyfile(ISLANDS_SAMPLE / 'Program.cs', cell / 'Program.cs')
            shutil.copytree(ISLANDS_SAMPLE / 'Islands', cell / 'Islands')
        (cell / 'global.json').write_text(json.dumps({
            'sdk': {'version': sdk_version, 'rollForward': 'disable'},
            'msbuild-sdks': {'NetWasm.Sdk': version}}))
        (cell / 'NuGet.Config').write_text('<configuration><packageSources><clear/>'
            f'<add key="candidate" value="{escape(str(feed), {chr(34): "&quot;"})}"/>'
            '<add key="nuget.org" value="https://api.nuget.org/v3/index.json"/>'
            '</packageSources></configuration>')
        inputs = {str(p.relative_to(cell)): digest(p) for p in cell.rglob('*') if p.is_file()}
        row = {'kind': kind, 'variant': variant, 'profile': profile, 'collector': collector,
               'inputs': inputs, 'stages': {}}
        keep(index, row)

        def run(name, command, cell=cell, row=row, kind=kind, profile=profile):
            started = time.monotonic()
            with (cell / (name + '.stdout')).open('x') as out, (cell / (name + '.stderr')).open('x') as err:
                code = subprocess.run(command, cwd=cell, env=env, stdout=out, stderr=err).returncode
            print(f'{cell.name} {name}: exit {code}, {time.monotonic() - started:.1f} s', flush=True)
            row['stages'][name] = code
            keep(index, row)
            if code != 0:
                # The stage's own output, since the uploaded results carry only stderr and dotnet reports
                # build errors on stdout.
                for stream in ('stdout', 'stderr'):
                    text = (cell / f'{name}.{stream}').read_text(errors='replace').splitlines()
                    print(f'--- {kind}/{profile} {name} {stream} (last 80 lines)', *text[-80:], sep='\n')
            assert code == 0, f'{kind}/{profile}: {name} failed'

        if (cell / 'package.json').exists():
            run('npm', [shutil.which('npm'), 'ci', '--ignore-scripts', '--no-audit', '--no-fund'])
        run('restore', ['dotnet', 'restore', 'App.csproj', '--configfile', 'NuGet.Config', *selection])
        if verify is not None:
            verify(cell, run, 'verify-before')
        publish = ['dotnet', 'publish', 'App.csproj', '-c', profile, '--no-restore', '--disable-build-servers',
                   *selection]
        if kind == 'component' and component_optimization:
            row['optimization'] = component_optimization
            publish.append('-p:NetWasmOptimization=' + component_optimization)
        run('publish', publish)
        # The fixtures target netwasm0.1; the wit cell is the netwasm-app template's project, which targets
        # net10.0-netwasm, so each cell's deployment is the one publish folder its own framework wrote.
        publishes = sorted((cell / 'bin' / profile).glob('*/publish'))
        assert len(publishes) == 1, f'{kind}/{profile}: expected one publish folder, found {publishes}'
        published = publishes[0]

        def output_hashes(cell=cell, kind=kind, published=published):
            # Component mode executes build output through dotnet run,
            # whereas browser modes serve the published deployment.
            artifacts = cell / 'bin' if kind == 'component' else published
            # dotnet run writes <AssemblyName>.netwasm.{request,result,execution}.json.
            run_records = ('.netwasm.request.json', '.netwasm.result.json', '.netwasm.execution.json')
            return {str(p.relative_to(cell)): digest(p) for p in artifacts.rglob('*')
                    if p.is_file() and not p.name.endswith(run_records)}

        built_outputs = output_hashes()
        row['builtOutputs'] = built_outputs
        metadata_args = ['dotnet', 'msbuild', 'App.csproj', '-t:Build', '-p:Configuration=' + profile,
                         '-getItem:NetWasmComponentRuntime', '-nologo', '-v:quiet', *selection]
        if kind == 'component' and component_optimization:
            metadata_args.append('-p:NetWasmOptimization=' + component_optimization)
        run('runtime-metadata', metadata_args)
        text = (cell / 'runtime-metadata.stdout').read_text()
        start = text.rfind('\n{')
        metadata = json.loads(text[start + 1:] if start >= 0 else text)
        modules = metadata['Items']['NetWasmComponentRuntime']
        assert len(modules) == 1
        runtime = modules[0]
        target = variant_properties.get('NetWasmTarget', 'wasm32')
        assert runtime['WasmTarget'] == target
        assert collector is None or runtime['GarbageCollector'] == collector
        assert digest(Path(runtime['Identity'])) == runtime['Digest']
        assert output_hashes() == built_outputs, 'Metadata build changed published artifacts'
        row['resolvedRuntime'] = {'collector': runtime['GarbageCollector'], 'target': runtime['WasmTarget'],
                                  'sha256': runtime['Digest']}
        if kind == 'component':
            run('execute', ['dotnet', 'run', '--project', 'App.csproj', '-c', profile,
                            '--no-build', '--no-restore', *selection])
            row['execution'] = {
                'stdout42': (cell / 'execute.stdout').read_text().strip() == '42',
                'stderrEmpty': not (cell / 'execute.stderr').read_bytes(),
            }
            behavior_passed = all(row['execution'].values())
        elif target == 'wasm64':
            # Node.js runs it below: not every browser here has 64-bit memories.
            behavior_passed = True
        else:
            if browsers is not None:
                browsers.result()
            with app_lock:
                run('browser', [node, str(FIXTURES / 'run-browser.mjs'), str(published), kind,
                                str(cell / 'browser-result.json'), profile])
            row['browser'] = json.loads((cell / 'browser-result.json').read_text(encoding='utf-8'))
            behavior_passed = row['browser']['passed']
        if (cell / 'run-node.mjs').exists():
            # The same published app in Node.js, which can also ask for a garbage collection: its Node.js host and its
            # custom host, whichever it has. A failed case fails run.
            hosts = [path for kind_of_host in ('node', 'host') for path in (published / 'browser').glob(f'*.{kind_of_host}.mjs')
                     if not path.name.startswith('netwasm')]
            assert hosts, f'{kind}/{profile}: no host for Node.js'
            for module in hosts:
                with app_lock:
                    run(f'node-{module.name}',
                        [node, '--expose-gc', str(FIXTURES / kind / 'run-node.mjs'), str(module)])
        if verify is not None:
            verify(cell, run, 'verify-after')
        row['inputsUnchanged'] = all(digest(cell / p) == h for p, h in inputs.items())
        row['outputs'] = output_hashes()
        row['outputsUnchanged'] = row['outputs'] == built_outputs
        row['passed'] = behavior_passed and row['inputsUnchanged'] and row['outputsUnchanged']
        keep(index, row)
        progress.finish(cell.name, time.monotonic() - began, 'done' if row['passed'] else 'FAILED')
        assert row['passed']

    with concurrent.futures.ThreadPoolExecutor(parallel) as executor:
        running = [executor.submit(run_cell, index, *cell) for index, cell in enumerate(selected)]
        concurrent.futures.wait(running, return_when=concurrent.futures.FIRST_EXCEPTION)
        # A failed cell ends the run: those beside it finish, and what still waits does not start.
        for cell in running:
            cell.cancel()
    for cell in running:
        if not cell.cancelled():
            cell.result()
    assert len(summary['cells']) == len(selected)
    summary['passed'] = all(row['passed'] for row in summary['cells'])
    save()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--packages', type=Path, required=True, help='folder holding the NetWasm packages')
    parser.add_argument('--version', required=True, help='NetWasm package version to consume')
    parser.add_argument('--output', type=Path, required=True)
    parser.add_argument('--node', default=shutil.which('node'))
    parser.add_argument('--kinds', nargs='+', choices=KINDS, default=[k for k in KINDS if k != 'component'])
    parser.add_argument('--profiles', nargs='+', choices=['Debug', 'Release'], default=['Release'])
    parser.add_argument('--property', action='append', default=[], metavar='NAME=VALUE',
                        help='an MSBuild property for every cell (repeatable)')
    parser.add_argument('--collectors', nargs='+', choices=['Compact', 'NetWasm', 'NetWasmGen', 'Bump'], default=[None],
                        help="each kind again with each NetWasmGarbageCollector (default: the runtime pack's)")
    parser.add_argument('--parallel', type=int, default=1, help='cells to run at once (default: 1)')
    parser.add_argument('--install-browsers', action='store_true', help='install the browsers beside the first cells')
    args = parser.parse_args()
    if args.parallel < 1:
        parser.error('--parallel must be at least 1')
    properties = dict(item.split('=', 1) for item in args.property)
    root = args.output.resolve()
    root.mkdir(parents=True, exist_ok=False)
    env = consumer_environment(root)
    sdk_version = subprocess.run(['dotnet', '--version'], cwd=root, env=env, check=True,
                                 capture_output=True, text=True).stdout.strip()
    summary = {'candidate': args.version, 'cells': []}

    def save():
        (root / 'summary.json').write_text(json.dumps(summary, indent=2))

    with concurrent.futures.ThreadPoolExecutor(1) as installer:
        browsers = installer.submit(install_browsers, root / 'install-browsers.log') if args.install_browsers else None
        run_cells(root=root, env=env, feed=args.packages.resolve(), version=args.version, sdk_version=sdk_version,
                  node=args.node, kinds=args.kinds, profiles=args.profiles, collectors=args.collectors, summary=summary,
                  save=save, properties=properties, parallel=args.parallel, browsers=browsers)
        if browsers is not None:
            browsers.result()


if __name__ == '__main__':
    main()
