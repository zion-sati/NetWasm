# Targets and output formats

The WebAssembly memory width and the packaging format are separate choices.
See the [support status and roadmap](support-status.md) for the canonical
classification of this boundary and the remaining work.

| Output | wasm32 | wasm64 / Memory64 |
| --- | --- | --- |
| `compile` core module | Supported | Supported |
| Raw core module + JavaScript manifest/adapter | Supported | Supported with checked `BigInt` address transport |
| `componentize` Component output | Supported with WASI 0.3 | Rejected with `NW1010` |

`wasm32` uses 32-bit addresses and managed references. `wasm64` uses Memory64
`i64` address/reference transport while semantic IDs and lengths retain their
defined widths. Select the width with `--target`; the default is wasm32. The
runtime layout and native runtime target must match the application target.

## Browser and runtime requirements

NetWasm output uses the standardized WebAssembly exception-handling
instructions (`try_table` and `exnref`), fixed-width SIMD, bulk memory,
reference types, multi-value, non-trapping float-to-int conversions,
sign-extension operations and mutable globals. Exception handling is the most
recent of these, so it decides the oldest browsers that run NetWasm output. In
a browser that predates it, `open()` and `run()` fail with a
`NetWasmUnsupportedBrowserError` that names the missing features and the
versions below.

| Browser | wasm32 | wasm64 (Memory64) |
| --- | --- | --- |
| Chrome and Edge | 137 (May 2025) | 137 |
| Firefox | 131 (October 2024) | 134 (January 2025) |
| Safari on macOS and iOS | 18.4 (March 2025) | Not supported |

A project that sets [`NetWasmRelaxedSimd`](optimization.md#relaxed-simd) also needs
an engine with relaxed SIMD.

Node.js runs NetWasm output from 24.15. The SDK's local launcher uses the
Node.js from `NetWasm.HostTools`, which meets this; the requirement applies
when you host raw output in your own Node.js. Browser deployments use a single
linear memory, so they do not depend on multi-memory support. The versions come
from the [WebAssembly feature status](https://webassembly.org/features/) table.

## Per-application runtime and memory layout

The runtime pack supplies relocatable archives rather than fixed-address
runtime tiers. Each application records its static-data end in
`runtime-layout.json`; runtime materialization aligns the runtime base using
the manifest's current 16-byte alignment and links the matching target archive
and system-library closure. The manifest validates 4-byte pointers for wasm32
and 8-byte pointers for wasm64, and the linker machine, archive, and layout
must agree.

The native stack is fixed at 64 KiB. It is at the start of memory, below the
application's static data, so native code that overflows it traps instead of
overwriting other data. The default initial heap is 64 KiB and
initial memory is rounded to the 64 KiB WebAssembly page size. The heap can
grow up to the selected maximum when the host permits it; the stack does not
grow with the heap. The maximum defaults to
the target's cap, 65,535 pages (4 GiB less 64 KiB) for wasm32 and 16 GiB for wasm64;
`NetWasmMaximumMemorySizeBytes` sets a lower one. These are limits, not
pre-reserved runtime capacity or a wasm64 architectural limit.

Raw core output is the explicit JavaScript host path. The generated manifest
and adapter describe consumer-supplied imports/exports; browser APIs are not
implicit. This path supports both widths.

Component packaging uses the wasm32 + WASI 0.3 (`cm32p2`) toolchain. The CLI accepts the target spelling `wasm64`, but the capability
check fails before packaging with `NW1010` because the current stable external
encoder/toolchain does not provide an end-to-end Memory64 Component path. The
request is never silently downgraded to wasm32. Internal `cm64p2` names do not
change that support boundary.

WASI 0.3 is independent: it neither solves nor waits on the missing `cm64p2`
Memory64 Component encoder, canonical ABI, runtime, and host chain. User-defined
WIT functions may be `async func`, bound to `Task`. Use wasm32
for Components and wasm64 for a raw core module under its explicit host
contract.

## Code splitting

With `NetWasmCodeSplitting` on, a raw core module comes with one extra core
module per piece, `<AssemblyName>.<piece>.lazy.wasm`, beside the application
module and listed in `deployment.json` with the role `lazy-piece`. A piece
imports the main module's memory, split table, exception tags, globals and
functions from the module `netwasm.split.main`; only NetWasm's JavaScript host
instantiates it. `nwc -codesplitting+` writes the unlinked pieces as
`<output stem>.<piece>.piece.wasm` and lists them in
`<output>.lazy-pieces.json`. Component and plain core module outputs do not
split. See [code splitting](code-splitting.md).

## Contributor and qualification rule

Do not triage the known `cm64p2` result as a compiler failure. When a test asks
the current pinned toolchain to package a wasm64 Component and receives
`NW1010` for the unavailable Memory64 Component capability, record that cell as
externally blocked and stop that cell. Do not retry with hidden flags, silently
downgrade it to wasm32, fork or upgrade external tools, substitute raw-core
output for the Component assertion, or infer that WASI 0.3 changes the result.

This stop rule applies only to wasm64 **Component packaging**. The matching raw
wasm64 core module remains a first-class target and must still be compiled,
validated, executed, and semantically asserted. Revisit the Component cell only
when NetWasm deliberately updates its pinned Component toolchain/capability
contract or the project explicitly starts a `cm64p2` enablement phase.
