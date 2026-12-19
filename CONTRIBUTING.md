# Contributing to NetWasm

NetWasm is a compiler, runtime and CoreLib project. A useful change begins with
a small reproducible case and makes the affected boundary explicit: CIL input,
validation, reachability, emitted Wasm, runtime ABI, CoreLib semantics, or host
interop.

## Local setup

Use the pinned versions in `global.json` and `eng/toolchain.json`. Building
the toolchain or regenerating runtime packs is a maintainer workflow: it needs
Git, Python 3 and the full pinned Emscripten 6.0.7 SDK. On macOS or Linux:

```sh
git clone https://github.com/emscripten-core/emsdk.git ~/emsdk
cd ~/emsdk
./emsdk install 6.0.7
./emsdk activate 6.0.7
source ~/emsdk/emsdk_env.sh
export NETWASM_EMSDK_ROOT="$EMSDK"
```

On Windows, install Git and Python 3, then use the official `emsdk.ps1`
installer for version 6.0.7 and set `NETWASM_EMSDK_ROOT` to that installation.
Tests that build the native runtime run `eng/build-netwasm-runtime.sh` with
`bash`, which on Windows can resolve to WSL's; set `NETWASM_BASH_PATH` to Git's
(`C:\Program Files\Git\bin\bash.exe`) to run them with that one instead.
The ordinary package consumer workflow in the [quickstart](QUICKSTART.md) does
not need these maintainer tools.

From the repository root, run:

```sh
dotnet restore NetWasm.slnx
npm ci
eng/verify-toolchain.sh
dotnet build NetWasm.slnx -c Release --no-restore
```

Run `eng/build-packages.sh` from a clean checkout to reproduce the complete
core package set. The command stages only the checked-in locked Toolchain
closures and the checksum-pinned official wasm-tools WASI archive; it never
publishes packages.

The default verifier checks only that source-build contract. Contributors who
run the complete cross-host qualification matrix can install the additional
exact WABT, wasm-tools and Wasmtime versions from `eng/toolchain.json`, select
the repository's exact Node version, and run
`eng/verify-toolchain.sh --qualification`.

Run the smallest relevant test project or end-to-end fixture before proposing a
change. Compiler changes should include a focused regression that demonstrates
the input and expected behavior. CoreLib ports must retain upstream headers
and license notices.

Every test in `tests/NetWasm.Compiler.Tests` compiles a whole program, so one
test process running all of them fragments its heap until the garbage collector
stalls. `dotnet test` on that project therefore needs a `--filter`. Run the
whole project, or a large selection, in isolated processes with
`python3 eng/run-compiler-tests-sharded.py [--filter ...]`.

A test that asserts how long something takes is marked
`[Trait("Category", "Performance")]`. Its result depends on the load on the
machine, so the pull request and release checks exclude that category.
Run those tests on an otherwise idle machine with
`dotnet test <project> --filter Category=Performance`.

## Pull request checks

The aggregate `CI` check is the authoritative pull request result. Markdown and
package-description-only changes use a focused documentation check. Changes to
the reviewed CI workflow and its supporting classifiers, verifiers, timing data
and tests use a focused CI-infrastructure check. Source, package, toolchain and
mixed changes run the complete compiler, native-host and SDK qualification
matrix.

After a fully qualified pull request is merged without changing its tree, the
main-branch workflow verifies and reuses that exact qualification receipt. A
missing or mismatched receipt falls back to the normal checks for the merged
change.

## Scope and review

The [review standards](docs/review-standards.md) set out the conventions the
code follows and what a reviewer checks a change against. Read them before
changing the compiler.

- Keep public behavior, generated output, and tests in the same reviewable
  change where practical.
- Do not add a dependency or host capability without documenting the resulting
  target boundary.
- Do not remove or rewrite upstream license, copyright, or provenance notices.
- Do not commit build output, coverage, generated diagnostics, local paths, or
  editor/session state.
- Do not treat the current implementation as a promise of desktop-.NET
  compatibility.

New source files that NetWasm writes start with its notice, naming the license
that [`LICENSE-MAP.md`](LICENSE-MAP.md) gives the file's path:

```csharp
// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0
```

C, JavaScript, Python and shell files use the same two lines in their own
comment syntax, after any `#!` line. Files ported from upstream keep upstream's
notice. `eng/tests/test_source_headers.py` checks both.

Every NetWasm-specific user-visible change must update its owning page under
`docs/` in the same change. This includes diagnostics, target/output and
Component Model/WASI boundaries, CLI options/artifacts, CoreLib/runtime
deviations, host/deployment contracts, and intentional limitations. Feature
documentation lands with the feature; do not document unfinished SDK, package,
HTTP, DI, or other capabilities as available. Review the affected pages and
their links in GitHub's rendered Markdown before submitting the change.

Use the repository's issue tracker for reproducible bugs and narrowly scoped
proposals after the public host is available.

## Contributor license agreement

Every contributor must accept the [NetWasm Contributor License Agreement](CLA.md)
before a pull request can be merged. The pull request check identifies every
committer who has not signed and provides the exact acceptance phrase. A
contributor only needs to sign Version 1.0 once. A future revision that requires
renewed consent will use a new signature record.
