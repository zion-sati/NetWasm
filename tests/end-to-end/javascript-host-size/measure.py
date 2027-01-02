#!/usr/bin/env python3
# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

"""Size and startup cost of the JavaScript a JsModule app publishes, for five fixed cases.

Publishes each app with the NetWasm.Sdk version given and prints, for each, the bytes of its published JavaScript: raw,
gzip -9 and Brotli 11, each file compressed by itself, as a server sends it. For the Node.js apps it also prints the user
instructions Node.js needs to load the app, and to load it, start it and make one call, less those of an empty script.
Instructions need Linux `perf`; without it only the sizes are printed.
"""

import argparse
import gzip
import json
import os
from pathlib import Path
import re
import shutil
import subprocess

FIXTURES = Path(__file__).resolve().parent
APPS = [('empty', 'node'), ('one', 'node'), ('interop', 'page'), ('interop', 'node'), ('everything', 'node')]
# One thread and no optimizing tiers: the same run costs the same instructions.
NODE_FLAGS = ['--single-threaded', '--no-opt', '--no-sparkplug', '--no-maglev', '--no-wasm-dynamic-tiering',
              '--wasm-lazy-compilation', '--max-semi-space-size=64', '--hash-seed=1']


def sizes(folder, node):
    files = {}
    for path in sorted(folder.rglob('*.mjs')):
        data = path.read_bytes()
        brotli = subprocess.run([node, '-e', 'process.stdout.write(String(require("zlib").brotliCompressSync('
                                 'require("fs").readFileSync(process.argv[1])).length))', str(path)],
                                check=True, capture_output=True, text=True).stdout
        files[str(path.relative_to(folder))] = [len(data), len(gzip.compress(data, 9, mtime=0)), int(brotli)]
    return files


def instructions(node, runs, *arguments):
    counts = []
    for _ in range(runs):
        result = subprocess.run(['perf', 'stat', '-x,', '-e', 'instructions:u', node, *NODE_FLAGS,
                                 str(FIXTURES / 'start.mjs'), *arguments], capture_output=True, text=True)
        assert result.returncode == 0, result.stderr[-2000:]
        # A machine with two kinds of core prints one line for each.
        counts.append(sum(int(line.split(',')[0]) for line in result.stderr.splitlines()
                          if 'instructions' in line and line.split(',')[0].isdigit()))
    return min(counts)


def main():
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument('--version', required=True, help='the NetWasm.Sdk version')
    parser.add_argument('--output', type=Path, required=True, help='a new folder for the builds and result.json')
    parser.add_argument('--node', default=shutil.which('node'))
    parser.add_argument('--runs', type=int, default=8)
    parser.add_argument('--property', action='append', default=[], help='an MSBuild property for every app, NAME=VALUE')
    args = parser.parse_args()
    args.output.mkdir(parents=True)
    counted = shutil.which('perf') is not None
    base = instructions(args.node, args.runs, '-', 'nothing', 'load') if counted else 0
    results = {}
    print(f"{'app':18} {'raw':>9} {'gzip':>8} {'brotli':>8} {'load':>9} {'and call':>9}")
    for app, host in APPS:
        cell = args.output / f'{app}-{host}'
        shutil.copytree(FIXTURES / app, cell)
        project = cell / 'App.csproj'
        project.write_text(re.sub('Sdk="NetWasm.Sdk"', f'Sdk="NetWasm.Sdk/{args.version}"', project.read_text()))
        with (cell / 'publish.log').open('w') as log:
            subprocess.run(['dotnet', 'publish', str(project), '-c', 'Release', '--disable-build-servers',
                            f'-p:NetWasmJavaScriptHosts={host}', *[f'-p:{value}' for value in args.property]],
                           check=True, stdout=log, stderr=subprocess.STDOUT)
        published = next((cell / 'bin' / 'Release').glob('*/publish'))
        files = sizes(published, args.node)
        total = [sum(size[i] for size in files.values()) for i in range(3)]
        row = results[f'{app}-{host}'] = {'files': files, 'raw': total[0], 'gzip': total[1], 'brotli': total[2]}
        if counted and host == 'node':
            entry = str(next(published.rglob('HostSize.node.mjs')))
            row['load'] = instructions(args.node, args.runs, entry, app, 'load') - base
            row['call'] = instructions(args.node, args.runs, entry, app, 'call') - base
        counts = [f'{row[key] / 1e6:8.1f}M' if key in row else ' ' * 9 for key in ('load', 'call')]
        print(f"{app + ' ' + host:18} {total[0]:9} {total[1]:8} {total[2]:8} {counts[0]} {counts[1]}", flush=True)
        (args.output / 'result.json').write_text(json.dumps(results, indent=2) + os.linesep)


if __name__ == '__main__':
    main()
