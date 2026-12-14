# Performance compared with Mono AOT and desktop .NET

NetWasm runs our allocation and garbage-collection benchmarks faster than
Mono AOT, compiled from the same C# source and run by the same Wasmtime. With
NetWasmGC it also takes less time than desktop .NET 11's JIT and desktop
NativeAOT on all three workloads. Without allocation, NetWasm takes less time
than Mono AOT on three of the four workloads and ties on the fourth. On async
code, compiled with runtime async on both sides, NetWasm takes 0.60 of desktop
.NET 11's JIT time and 0.73 of NativeAOT's, and less than a fifth of Mono
AOT's (geometric means).

## Results

Median time of 15 runs in milliseconds, with the fastest and slowest run:

| Workload | NetWasm, NetWasmGC | NetWasm, Compact | Mono AOT | Desktop .NET 11 JIT | Desktop .NET 11 NativeAOT |
| --- | ---: | ---: | ---: | ---: | ---: |
| Full transaction | **25.4** (25.3–26.1) | 34.3 (34.2–35.0) | 56.4 (56.1–56.7) | 49.3 (48.7–50.0) | 32.1 (32.0–32.4) |
| Retained object graph | **4.3** (4.2–4.4) | 9.1 (9.1–9.2) | 14.1 (14.0–14.4) | 9.6 (9.5–9.7) | 7.4 (7.4–7.7) |
| UI churn | **4.9** (4.8–5.2) | 9.3 (9.3–9.8) | 26.5 (26.5–27.1) | 8.6 (8.5–8.8) | 6.6 (6.5–7.0) |

NetWasm with NetWasmGC takes 55%, 70% and 82% less time than Mono AOT on the
three workloads and 48%, 55% and 43% less than the desktop JIT. It also takes
less time than desktop NativeAOT on all three: 21% less on the full transaction,
42% on the object graph and 26% on UI churn. Compact, the size-first default,
takes 39%, 35% and 65% less time than Mono AOT on the three workloads.

| Wasm build | Program size (Brotli 11) | Peak linear memory: transaction, graph, churn |
| --- | ---: | ---: |
| NetWasm, NetWasmGC | 101,674–178,207 B (24,788–44,730 B) | 20.9, 15.7 and 7.3 MiB |
| NetWasm, Compact | 99,428–175,396 B (23,707–43,518 B) | 17.4, 12.5 and 1.6 MiB |
| Mono AOT | 7,775,551–7,857,739 B (1,584,062–1,593,344 B) | 50.0, 50.0 and 50.0 MiB |

Mono reserves 50 MiB of linear memory when it starts, so its peak on every
workload is that reservation rather than its live data. Desktop .NET runs
native code, so it has no linear memory or Wasm program size.

## Without allocation

The three workloads above allocate heavily, so they largely measure memory
management. Four more take allocation out of the timed region: each program
fails if that region allocates a byte or triggers a collection.

- **Preallocated transaction** (`transaction`, `preallocated 100000 101`) runs
  the full transaction's aggregation over containers created and warmed before
  timing: library work without allocation.
- **n-body** (`nbody`, 1,000,000 steps) is the Computer Language Benchmarks
  Game simulation of the Sun and the four gas giants in double precision.
- **Quicksort** (`sort`, 10 rounds) sorts 100,000 integers in place, refilled
  from seed data every round.
- **CRC-32** (`crc32`, 16 passes) computes a table-driven CRC-32 over 1 MiB.

The last three use no library code. Median time of 15 runs in milliseconds,
with the fastest and slowest run:

| Workload | NetWasm, NetWasmGC | NetWasm, Compact | Mono AOT | Desktop .NET 11 JIT | Desktop .NET 11 NativeAOT |
| --- | ---: | ---: | ---: | ---: | ---: |
| Preallocated transaction | **12.9** (12.8–12.9) | 13.0 (12.9–13.1) | 22.5 (22.3–22.7) | 11.0 (11.0–11.1) | 7.6 (7.5–7.7) |
| n-body | **52.3** (52.2–52.7) | 52.3 (52.2–52.9) | 53.2 (53.2–53.8) | 63.3 (63.2–65.2) | 62.8 (62.7–63.1) |
| Quicksort | **53.6** (53.6–53.8) | 53.7 (53.6–54.7) | 59.6 (59.4–60.1) | 48.7 (48.5–48.9) | 48.3 (48.1–48.5) |
| CRC-32 | 47.3 (47.3–47.9) | 47.3 (47.3–47.9) | 47.3 (47.3–47.8) | 46.9 (46.9–47.7) | 46.9 (46.8–47.6) |

Without allocation, NetWasm takes 43% less time than Mono AOT on the
transaction's library work, 10% less on the quicksort and 2% less on n-body,
and ties on CRC-32. Desktop .NET runs the preallocated transaction and the
quicksort faster than either Wasm build, and every build, Mono AOT's included,
is within 1% on CRC-32. So much of NetWasm's lead over desktop .NET on the allocating
workloads comes from allocation and collection.

On n-body, desktop .NET 11 is slower than both Wasm builds. Desktop .NET 10's
JIT runs the same program in about 53.5 ms on this machine, measured separately,
so that difference reflects .NET 11 rather than Wasm outrunning native code.

## Async

NetWasm compiles every async method with .NET 11's runtime async, and so does
desktop .NET 11 here: its libraries ship compiled with runtime async, and the
benchmark turns it on for the workloads' own methods. The desktop JIT runs with
tiering off, so both run optimized code from the first call. Mono AOT cannot run
runtime-async methods
([dotnet/runtime#137984](https://github.com/dotnet/runtime/issues/137984)), so
it runs state machines, as Blazor WebAssembly does on .NET 11.

Three workloads, 23 scenarios. Each suspends and resumes on a single-threaded
event loop, so every runtime runs the same interleaving and the checksum is
exact:

- **Async patterns** (`async`): awaits that complete at once, a chain of ten
  awaits, `Task.Yield`, an `IValueTaskSource`, two loops handing a value back
  and forth, an async iterator, `Task.WhenAll`, and exceptions caught ten
  methods up, before and after a suspension.
- **CoreLib** (`corelib-async`): `Stream.CopyToAsync`, `StreamReader`,
  `ReadExactlyAsync`, `BufferedStream`, `StreamWriter` and
  `SemaphoreSlim.WaitAsync`, over a stream that suspends on every read and
  write, so CoreLib's own loops suspend and resume.
- **Libraries** (`libraries-async`): `System.Text.Json` writing and reading
  over such a stream and from memory, a pipe, a bounded channel and
  `DeflateStream`.

Median time of 15 runs in milliseconds, with the fastest and slowest run; the
fastest build in each row is in bold:

| Scenario | NetWasm, NetWasmGC | NetWasm, Compact | Mono AOT | Desktop .NET 11 JIT | Desktop .NET 11 NativeAOT |
| --- | ---: | ---: | ---: | ---: | ---: |
| `async-completed` | 0.77 (0.77–0.77) | 0.77 (0.77–0.80) | 18.4 (18.4–18.6) | **0.47** (0.46–0.50) | 0.81 (0.81–0.85) |
| `async-valuetask-completed` | **0.60** (0.60–0.62) | 0.60 (0.60–0.63) | 21.0 (21.0–21.1) | 0.81 (0.81–0.82) | 1.12 (1.12–1.15) |
| `async-chain` | 0.32 (0.32–0.33) | **0.32** (0.32–0.34) | 19.8 (19.7–20.0) | 0.74 (0.73–0.74) | 1.17 (1.17–1.20) |
| `yield` | **7.61** (7.60–8.09) | 9.53 (9.40–9.84) | 25.3 (25.2–26.1) | 24.3 (17.9–25.8) | 20.8 (18.6–25.4) |
| `value-task-source` | **10.1** (10.1–10.2) | 12.4 (12.4–12.5) | 46.1 (45.7–46.5) | 33.2 (27.7–39.7) | 28.9 (27.7–38.9) |
| `ping-pong` | **12.6** (12.6–13.1) | 16.5 (16.4–17.0) | 35.3 (35.0–35.7) | 30.4 (27.7–42.4) | 22.8 (19.1–32.6) |
| `async-iterator` | 4.71 (4.69–4.86) | 4.80 (4.79–4.98) | 24.8 (24.8–25.4) | 9.21 (8.88–9.96) | **4.21** (4.08–4.25) |
| `when-all` | **14.6** (14.6–14.7) | 20.8 (20.7–21.0) | 36.1 (35.9–37.2) | 33.0 (32.0–36.3) | 31.3 (30.0–33.5) |
| `yield-chain` | **5.83** (5.82–5.89) | 7.70 (7.68–8.01) | 53.7 (52.9–54.5) | 15.1 (14.6–19.6) | 14.7 (13.8–18.3) |
| `exception-chain` | **4.05** (4.04–4.17) | 4.09 (4.06–4.24) | 440.0 (437.7–452.2) | 22.2 (22.0–23.3) | 9.14 (9.04–9.19) |
| `exception-chain-yield` | 7.88 (7.84–8.21) | 8.10 (8.07–8.15) | 201.1 (200.4–202.3) | 6.72 (6.65–7.95) | **3.62** (3.53–4.09) |
| `stream-copy` | **6.90** (6.89–6.94) | 8.17 (8.16–8.31) | 27.1 (26.9–27.2) | 8.56 (8.41–11.1) | 8.50 (8.22–11.0) |
| `read-lines` | 7.50 (7.46–7.58) | 9.32 (9.28–9.42) | 35.9 (35.5–36.4) | 7.63 (7.41–9.53) | **6.89** (6.73–9.63) |
| `read-exactly` | **8.17** (8.15–8.24) | 9.81 (9.79–9.83) | 34.3 (33.7–34.6) | 21.8 (19.5–27.9) | 14.3 (14.1–19.7) |
| `buffered-read` | 7.48 (7.45–7.56) | 8.97 (8.95–9.06) | 29.1 (28.9–30.5) | 7.39 (7.18–8.44) | **6.36** (5.91–8.23) |
| `stream-writer` | 5.95 (5.91–6.00) | 7.84 (7.83–7.86) | 23.1 (22.9–23.4) | 6.41 (6.31–8.29) | **5.71** (5.57–6.67) |
| `semaphore` | **6.40** (6.39–6.44) | 8.82 (8.80–9.06) | 16.4 (16.3–16.6) | 13.4 (12.8–14.5) | 10.1 (9.86–11.5) |
| `json-write` | 7.69 (7.64–8.00) | 8.26 (8.23–8.59) | 18.2 (17.9–19.4) | 8.19 (7.94–8.85) | **6.20** (6.07–6.76) |
| `json-read` | 7.41 (7.37–7.53) | 8.04 (8.02–8.47) | 19.6 (19.6–19.9) | 9.64 (9.38–10.5) | **5.91** (5.70–6.60) |
| `json-read-ready` | 8.62 (8.59–8.89) | 8.96 (8.94–9.25) | 19.5 (19.4–20.5) | 8.13 (8.07–8.24) | **4.42** (4.40–4.75) |
| `pipe` | **8.41** (8.38–8.64) | 9.82 (9.81–9.86) | 21.7 (21.5–21.9) | 16.2 (10.4–19.8) | 14.1 (8.69–14.8) |
| `channel` | **8.28** (8.25–8.37) | 10.1 (10.1–10.2) | 71.0 (70.7–71.7) | 22.3 (21.3–24.3) | 18.6 (11.8–20.2) |
| `deflate-read` | 8.94 (8.93–9.19) | 9.55 (9.52–9.66) | 18.4 (18.3–18.5) | 8.17 (7.98–9.20) | **7.08** (7.03–7.60) |

Across the 23 scenarios, NetWasm with NetWasmGC takes 0.60 of the desktop
JIT's time and 0.73 of desktop NativeAOT's (geometric means): less time than
the JIT in 18 scenarios and than NativeAOT in 14. It takes 0.16 of Mono AOT's
time, less in all 23. By workload, against NativeAOT, it takes 0.57 of the time
on the async patterns, 0.86 on CoreLib's loops and 1.00 on the libraries'.
Compact, the size-first default collector, takes up to 1.4 times as long on
the scenarios that suspend on every iteration. Every run's checksum matched
desktop .NET's.

The async patterns' NetWasmGC module is 248,406 bytes (46,892 with Brotli-11),
against Mono AOT's 8,645,373 (1,770,865).

## Micro-benchmarks

dotnet/performance's runtime micro-benchmarks, with its `System.Numerics`
vector, `System.Runtime.Intrinsics`, `System.Memory` and async benchmarks, and
NetWasm's own workloads, compiled from the same source for each runtime: 2,391
cases that all three run. NetWasm's workloads are a search for the largest prime
below 10,000,000 by trial division, with a remainder test and with a single
division, the timed regions of the three allocation workloads above, called
repeatedly in one process, and loops that read a span at a pixel's neighbors.
The Async family adds the async patterns above and two of dotnet/runtime's
runtime async microbenchmarks. Geometric mean of NetWasm's time over the other
runtime's, lower is faster:

| Family | Cases | NetWasm / Mono AOT | NetWasm / desktop .NET 11 JIT |
| --- | ---: | ---: | ---: |
| Async | 171 | 0.11 | 0.68 |
| NetWasm workloads | 10 | 0.45 | 0.79 |
| Runtime | 386 | 0.38 | 0.63 |
| Math | 96 | 0.72 | 1.16 |
| `System.Memory` spans | 370 | 0.49 | 1.14 |
| `System.Numerics` vectors | 770 | 0.33 | 1.16 |
| `System.Runtime.Intrinsics` | 588 | 0.27 | 1.10 |
| All | 2,391 | 0.33 | 0.99 |

Two cases never use what they compute, and Mono AOT's LLVM removes their work
and times an empty loop. They are left out of the NetWasm / Mono AOT means;
counting them, the overall ratio is still 0.33.

[Micro-benchmark results](micro-benchmarks.md) lists every case. The three
runtimes ran interleaved: the cases went in chunks of 25, each chunk ran on
every runtime one after another with the order rotating from chunk to chunk and
round to round, and each runtime kept its fastest of two rounds. NetWasm ran at
`O3` with NetWasmGC and wasm-opt repeated until the module stops shrinking
(`NetWasmOptimizerConverge=true`), as a release build in CI would, Mono AOT as configured below, and the desktop JIT with
tiering off, so it runs optimized code from the start. NetWasm and desktop .NET
compile the benchmarks' async methods with runtime async; Mono AOT runs them as
state machines. The benchmarks are
dotnet/performance at commit `ceb046992aa203f881d7c8a29d50a105805ecb42`, with
BenchmarkDotNet replaced by a plain timing loop that every runtime shares.
`compiler-qualification/micro-benchmarks/` holds the harness, and its
[README](../compiler-qualification/micro-benchmarks/README.md) gives the command
that reproduces the table.

### How the timing loop calls a case

The loop calls each case through a call site of its own: two jump tables, then
a direct call to a method that is never inlined. Every runtime runs the same few
instructions to reach a case, whichever case it is, so the times compare the
cases themselves, and a case's time does not depend on the other cases in the
build.

The loop used to call every case through one delegate, so each time included
that runtime's delegate call, which costs each runtime differently. NetWasm
finds a delegate's method by searching every method that delegates of its
signature call, so a case's time depended on where it fell in that search. On
Mono AOT, a delegate call costs much more than a direct call. With the same Mono
AOT and desktop .NET toolchains, the change took 32% off Mono AOT's times for
the synchronous cases and added 24% to desktop .NET 11's. NetWasm's overall
ratios moved from 0.27 to 0.33 of Mono AOT's time, and from 1.41 to 0.99 of
desktop's. The async cases time their own loop, and Mono AOT's and desktop's
times for them moved by 1% or less. Benchmarks that are about delegate calls,
such as `PerfLabTests.DelegatePerf`, still make them.

## What was measured

The workloads are in `compiler-qualification/runtime-performance/workloads/`:

- **Full transaction** (`full 100000 101`) creates 100,000 transactions,
  normalizes account strings, deduplicates through `HashSet<int>` and sums
  `decimal` balances in a `Dictionary<string, decimal>`. Its containers grow
  from empty, so allocation and collection are part of the time.
- **Retained object graph** (`object-graph 100000`) builds a graph of 100,000
  small objects that stays alive.
- **UI churn** (`ui-churn 500`) keeps an array alive and replaces a slice of it
  every frame for 500 frames, allocating many short-lived objects.

Each program times its own work with `Stopwatch`, so process start, Wasm
compilation and runtime start-up are not included. Every run is a fresh
process. After 3 warmup runs, 15 runs of each build are interleaved, rotating
their order every round, and the median is reported. Every run's checksum must
equal the result desktop .NET 11 computes. Peak linear memory is measured by a
small Wasmtime host that follows every memory's growth.

## Versions and settings

- **NetWasm:** 0.17.0, `NetWasmOptimization=O3` and `NetWasmOptimizerConverge=true`,
  with `NetWasmGarbageCollector` set to `NetWasm` or `Compact`. The figures are the lower median of two
  15-run cohorts.
- **Mono AOT:** .NET 11 (SDK 11.0.100) with the
  `wasi-experimental` workload (Mono runtime pack 11.0.0) and
  wasi-sdk 33.0, building for `wasi-wasm` in Release with `RunAOTCompilation`,
  `WasmSingleFileBundle`, `InvariantGlobalization` and Wasm SIMD
  (`WasmEnableSIMD`, with `-msimd128` for clang, which the workload's targets
  leave out). Mono compiles the program and CoreLib ahead of time and keeps its
  interpreter for methods it cannot compile.
- **Desktop .NET:** .NET 11 (SDK 11.0.100), with the default
  tiered JIT and with NativeAOT; for the async workloads, the JIT with tiering
  off and NativeAOT, both compiling the workloads' async methods with runtime
  async (`<Features>runtime-async=on</Features>`).
- **Comparison figures:** every build ran in the same rotation as NetWasm's,
  in both cohorts, and each figure is the lower median of the two.
- **Engine:** Wasmtime 50.0.1 for every Wasm build, compiling each module on one
  thread (`-C parallel-compilation=n`).
- **Host:** Apple M1 Max, macOS 27.2.1, otherwise idle.

## Reproduce

The harness needs Python 3, the .NET SDKs pinned in `eng/csharp15-toolchain.json`,
Wasmtime 50.0.1 on `PATH`, Node.js for the Brotli sizes, and Rust to build the
memory host. For the Mono row, install the .NET 11 SDK 11.0.100 with the
`wasi-experimental` workload and wasi-sdk 33.0. An empty `--feed` directory
restores the released NetWasm packages from NuGet.org:

```sh
python3 compiler-qualification/runtime-performance/collectors.py \
  --feed <empty-directory> 0.17.0 --output <new-directory> \
  --collectors NetWasm Compact \
  --mono-aot <dotnet-root> <wasi-sdk-root> \
  --desktop jit aot
```

For the workloads without allocation, add
`--scenarios transaction nbody sort crc32`. For the async workloads, list their
23 scenarios (`async-completed` through `deflate-read` in
`compiler-qualification/runtime-performance/run.py`) and compare desktop .NET
with tiering off: `--desktop jit-optimized aot`. It prints the table and writes
every run's time to `summary.json`.
`compiler-qualification/runtime-performance/README.md` describes the options.
See [Choosing a garbage collector](runtime-garbage-collection.md) for the
collector comparison on its own.

## Name functions in a profile

A published module keeps no function names, so a profiler shows its functions
only by index, such as Wasmtime's `wasm[0]::function[N]`. To name them, publish
a diagnostic twin of the same project and read the names from it. Never time
the twin.

- Set `NETWASM_KEEP_NAMES=1` for the twin's publish. The compiler's module
  merge then keeps every input's function names, runtime functions included,
  for components and plain modules alike.
- Binaryen drops the names whenever it strips debug information, so also set
  `NETWASM_WASM_OPT_PATH` to
  `compiler-qualification/runtime-performance/named-wasm-opt.py`, with
  `NETWASM_REAL_WASM_OPT` naming the restored `wasm-opt` and
  `NETWASM_NAMED_WASM_DIR` a directory for its output. With
  `NETWASM_KEEP_NAMES` set, every `wasm-opt` run keeps the names, and the copy
  of each stripped output is written there as `<name>.named.wasm`.

The twin's code must strip to the product's exact code, so its functions are
numbered as the product's and an index from a profile of the product names a
twin function. `profile.py` builds both, checks that, and attributes a
scenario's time to named functions with Wasmtime's guest profiler:

```sh
python3 compiler-qualification/runtime-performance/profile.py \
  --feed <feed> <version> --collector NetWasm \
  --scenarios object-graph --output <new-directory>
```

For instruction-level detail, record the product under `perf` with
`wasmtime run --profile=jitdump`, run `perf inject --jit`, and name the hot
functions from the twin. `compiler-qualification/runtime-performance/README.md`
describes the index mapping.
