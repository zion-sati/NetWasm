# Performance compared with Mono AOT and desktop .NET

NetWasm runs our allocation and garbage-collection benchmarks faster than
Mono AOT, compiled from the same C# source and run by the same Wasmtime. With
NetWasmGC it also takes less time than desktop .NET 11's JIT and desktop
NativeAOT on all three workloads. Without allocation, NetWasm takes less time
than Mono AOT on three of the four workloads and ties on the fourth. On async
code, compiled with runtime async on both sides, NetWasm takes 0.62 of desktop
.NET 11's JIT time and 0.76 of NativeAOT's, and less than a fifth of Mono
AOT's (geometric means).

## Results

Median time of 15 runs in milliseconds, with the fastest and slowest run:

| Workload | NetWasm, NetWasmGC | NetWasm, Compact | Mono AOT | Desktop .NET 11 JIT | Desktop .NET 11 NativeAOT |
| --- | ---: | ---: | ---: | ---: | ---: |
| Full transaction | **25.3** (25.2–25.3) | 38.1 (37.9–38.6) | 56.4 (56.1–57.4) | 49.3 (48.9–50.0) | 32.1 (31.9–33.3) |
| Retained object graph | **4.3** (4.3–4.4) | 11.8 (11.7–11.9) | 14.1 (14.1–14.6) | 9.7 (9.6–10.2) | 7.4 (7.4–7.6) |
| UI churn | **5.1** (5.1–5.2) | 19.7 (19.6–19.8) | 26.5 (26.4–27.1) | 8.6 (8.5–8.7) | 6.6 (6.5–6.8) |

NetWasm with NetWasmGC takes 55%, 69% and 81% less time than Mono AOT on the
three workloads and 49%, 55% and 40% less than the desktop JIT. It also takes
less time than desktop NativeAOT on all three: 21% less on the full transaction,
42% on the object graph and 22% on UI churn. Compact, the size-first default, takes less time than Mono AOT on all
three workloads.

| Wasm build | Program size (Brotli 11) | Peak linear memory: transaction, graph, churn |
| --- | ---: | ---: |
| NetWasm, NetWasmGC | 100,620–176,719 B (25,793–45,523 B) | 20.9, 15.7 and 7.3 MiB |
| NetWasm, Compact | 90,686–164,954 B (22,769–42,320 B) | 17.9, 12.5 and 1.7 MiB |
| Mono AOT | 7,775,551–7,857,739 B (1,583,588–1,593,123 B) | 50, 50 and 50 MiB |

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
| Preallocated transaction | **12.0** (12.0–12.1) | 12.1 (12.1–12.6) | 22.4 (22.3–22.6) | 11.0 (11.0–11.1) | 7.6 (7.6–7.9) |
| n-body | **52.3** (52.3–53.0) | 52.3 (52.3–52.7) | 53.2 (53.2–53.5) | 63.2 (63.1–63.4) | 62.8 (62.7–63.0) |
| Quicksort | **53.5** (53.4–57.5) | 53.8 (53.7–54.8) | 59.5 (59.4–59.8) | 48.6 (48.4–49.5) | 48.3 (48.1–48.7) |
| CRC-32 | 47.4 (47.3–47.6) | 47.4 (47.3–47.7) | 47.3 (47.3–47.9) | 46.9 (46.9–47.5) | 46.9 (46.8–46.9) |

Without allocation, NetWasm takes 46% less time than Mono AOT on the
transaction's library work, 10% less on the quicksort and 2% less on n-body.
Desktop .NET runs the preallocated transaction and the quicksort faster than
either Wasm build, and every build, Mono AOT's included, is within 1.2% on
CRC-32. So much of NetWasm's lead over desktop .NET on the allocating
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
| `async-completed` | 0.81 (0.81–0.82) | 0.85 (0.85–0.87) | 18.6 (18.4–18.9) | **0.47** (0.46–0.49) | 0.81 (0.81–0.81) |
| `async-valuetask-completed` | **0.61** (0.61–0.61) | 0.61 (0.61–0.62) | 21.0 (21.0–21.5) | 0.82 (0.81–0.83) | 1.12 (1.12–1.13) |
| `async-chain` | **0.32** (0.32–0.32) | 0.32 (0.32–0.33) | 19.8 (19.7–20.2) | 0.74 (0.73–0.76) | 1.17 (1.17–1.18) |
| `yield` | **7.43** (7.41–7.65) | 15.8 (15.8–16.2) | 25.4 (25.2–26.3) | 24.1 (19.0–25.7) | 23.0 (18.9–25.0) |
| `value-task-source` | **10.3** (10.3–10.6) | 20.4 (20.4–20.4) | 46.0 (45.8–46.5) | 32.3 (27.4–38.4) | 29.1 (28.7–38.4) |
| `ping-pong` | **12.7** (12.7–13.0) | 29.3 (29.2–29.8) | 35.2 (34.9–35.7) | 31.5 (27.8–41.0) | 25.7 (19.4–33.7) |
| `async-iterator` | 4.94 (4.92–4.97) | 5.27 (5.26–5.30) | 24.8 (24.7–24.9) | 9.19 (8.98–9.64) | **4.22** (4.13–4.30) |
| `when-all` | **14.9** (14.9–15.1) | 38.4 (38.2–38.9) | 36.1 (35.9–37.4) | 32.8 (31.4–37.9) | 31.4 (29.8–34.2) |
| `yield-chain` | **5.78** (5.77–5.88) | 13.5 (13.5–14.6) | 53.7 (53.5–54.1) | 14.8 (14.3–19.6) | 14.7 (14.3–18.8) |
| `exception-chain` | **4.04** (4.03–4.19) | 4.13 (4.11–4.20) | 439.7 (438.3–440.6) | 22.2 (22.1–22.4) | 9.15 (9.13–9.20) |
| `exception-chain-yield` | 7.85 (7.83–7.95) | 8.89 (8.86–9.00) | 201.3 (200.7–202.9) | 6.77 (6.62–7.73) | **3.59** (3.43–3.69) |
| `stream-copy` | **7.40** (7.38–7.45) | 12.8 (12.7–13.3) | 27.1 (26.8–27.6) | 8.78 (8.45–12.3) | 8.42 (8.12–10.9) |
| `read-lines` | 7.87 (7.82–7.95) | 14.8 (14.7–14.8) | 35.9 (35.6–36.6) | 7.48 (7.32–7.98) | **6.85** (6.76–7.39) |
| `read-exactly` | **8.64** (8.60–8.70) | 15.9 (15.9–16.0) | 34.3 (33.8–34.8) | 22.0 (19.5–27.5) | 14.3 (14.0–14.6) |
| `buffered-read` | 8.02 (7.99–8.08) | 14.3 (14.2–14.4) | 29.2 (28.9–30.0) | 7.31 (7.18–9.62) | **6.54** (5.87–6.82) |
| `stream-writer` | 6.31 (6.27–6.38) | 12.5 (12.5–12.6) | 23.0 (22.9–23.2) | 6.39 (6.24–6.83) | **5.76** (5.56–5.86) |
| `semaphore` | **7.46** (7.45–7.57) | 16.6 (16.6–16.7) | 16.3 (16.2–16.6) | 13.8 (12.6–15.0) | 10.2 (9.59–10.9) |
| `json-write` | 8.41 (8.37–8.46) | 10.8 (10.7–10.9) | 18.3 (18.1–18.8) | 8.67 (8.11–10.2) | **6.21** (6.06–7.33) |
| `json-read` | 7.70 (7.66–7.83) | 10.2 (10.2–10.3) | 19.6 (19.5–20.7) | 9.74 (9.51–11.7) | **5.92** (5.69–7.19) |
| `json-read-ready` | 9.07 (9.03–9.14) | 11.0 (11.0–11.1) | 19.5 (19.4–20.3) | 8.13 (8.05–8.30) | **4.43** (4.41–4.46) |
| `pipe` | **8.98** (8.95–9.04) | 15.2 (15.2–15.6) | 21.7 (21.5–22.0) | 16.2 (15.3–18.6) | 13.8 (8.55–16.8) |
| `channel` | **8.80** (8.79–9.08) | 17.0 (16.9–17.6) | 71.1 (70.6–71.6) | 22.2 (14.5–26.5) | 18.1 (11.8–20.5) |
| `deflate-read` | 9.18 (9.17–9.27) | 11.7 (11.6–11.8) | 18.4 (18.3–18.8) | 8.23 (7.98–9.30) | **7.13** (7.04–8.06) |

Across the 23 scenarios, NetWasm with NetWasmGC takes 0.62 of the desktop
JIT's time and 0.76 of desktop NativeAOT's (geometric means): less time than
the JIT in 17 scenarios and than NativeAOT in 13. It takes 0.17 of Mono AOT's
time, less in all 23. By workload, against NativeAOT, it takes 0.56 of the time
on the async patterns, 0.92 on CoreLib's loops and 1.07 on the libraries'.
Compact, the size-first default collector, takes up to 2.6 times as long on
the scenarios that suspend on every iteration. Every run's checksum matched
desktop .NET's.

The async patterns' NetWasmGC module is 231,474 bytes (46,722 with Brotli-11),
against Mono AOT's 8,645,373 (1,770,549).

## Micro-benchmarks

dotnet/performance's runtime micro-benchmarks, with its `System.Numerics`
vector, `System.Runtime.Intrinsics`, `System.Memory` and async benchmarks, and
NetWasm's own workloads, compiled from the same source for each runtime: 2,389
cases that all three run. NetWasm's workloads are a search for the largest prime
below 10,000,000 by trial division, with a remainder test and with a single
division, the timed regions of the three allocation workloads above, called
repeatedly in one process, and loops that read a span at a pixel's neighbors.
The Async family adds the async patterns above and two of dotnet/runtime's
runtime async microbenchmarks. Geometric mean of NetWasm's time over the other
runtime's, lower is faster:

| Family | Cases | NetWasm / Mono AOT | NetWasm / desktop .NET 11 JIT |
| --- | ---: | ---: | ---: |
| Async | 171 | 0.11 | 0.71 |
| NetWasm workloads | 10 | 0.45 | 0.79 |
| Runtime | 384 | 0.39 | 0.70 |
| Math | 96 | 0.73 | 1.19 |
| `System.Memory` spans | 370 | 0.41 | 1.54 |
| `System.Numerics` vectors | 770 | 0.24 | 1.88 |
| `System.Runtime.Intrinsics` | 588 | 0.20 | 1.85 |
| All | 2,389 | 0.27 | 1.41 |

Five cases never use what they compute, and Mono AOT's LLVM removes their work
and times an empty loop. They are left out of the NetWasm / Mono AOT means;
counting them, the overall ratio is still 0.27.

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

- **NetWasm:** 0.16.1, `NetWasmOptimization=O3` and `NetWasmOptimizerConverge=true`,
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
  --feed <empty-directory> 0.16.1 --output <new-directory> \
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
