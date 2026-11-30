# Performance compared with Mono AOT and desktop .NET

NetWasm runs our allocation and garbage-collection benchmarks faster than
Mono AOT, compiled from the same C# source and run by the same Wasmtime. With
NetWasmGC it also takes less time than desktop .NET 11's JIT and desktop
NativeAOT on all three workloads. Without allocation, NetWasm takes less time
than Mono AOT on three of the four workloads and ties on the fourth. On async
code, compiled with runtime async on both sides, NetWasm takes 0.64 of desktop
.NET 11's JIT time and 0.79 of NativeAOT's, and less than a fifth of Mono
AOT's (geometric means).

## Results

Median time of 15 runs in milliseconds, with the fastest and slowest run:

| Workload | NetWasm, NetWasmGC | NetWasm, Compact | Mono AOT | Desktop .NET 11 JIT | Desktop .NET 11 NativeAOT |
| --- | ---: | ---: | ---: | ---: | ---: |
| Full transaction | **25.9** (25.7–26.8) | 39.0 (38.8–39.7) | 56.9 (56.2–57.8) | 49.5 (48.5–50.6) | 32.4 (32.2–33.0) |
| Retained object graph | **4.3** (4.3–4.5) | 11.8 (11.7–12.2) | 14.1 (14.0–15.2) | 9.7 (9.6–9.8) | 7.5 (7.4–7.7) |
| UI churn | **5.1** (5.1–5.1) | 19.7 (19.6–19.9) | 26.5 (26.4–27.8) | 8.5 (8.5–9.3) | 6.6 (6.5–6.6) |

NetWasm with NetWasmGC takes 54%, 70% and 81% less time than Mono AOT on the
three workloads and 48%, 56% and 40% less than the desktop JIT. It also takes
less time than desktop NativeAOT on all three: 20% less on the full transaction,
43% on the object graph and 22% on UI churn. Compact, the size-first default, takes less time than Mono AOT on all
three workloads.

| Wasm build | Program size (Brotli 11) | Peak linear memory: transaction, graph, churn |
| --- | ---: | ---: |
| NetWasm, NetWasmGC | 101,710–186,742 B (25,576–46,446 B) | 20.9, 15.7 and 7.3 MiB |
| NetWasm, Compact | 90,892–173,299 B (22,447–43,036 B) | 17.9, 12.5 and 1.7 MiB |
| Mono AOT | 7,775,551–7,857,739 B (1,584,828–1,595,529 B) | 50, 50 and 50 MiB |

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
| Preallocated transaction | **12.3** (12.3–12.5) | 12.3 (12.3–13.0) | 22.5 (22.3–23.4) | 11.2 (11.0–11.6) | 7.7 (7.7–7.8) |
| n-body | **52.6** (52.4–52.7) | 52.3 (52.3–52.8) | 54.2 (53.2–54.2) | 63.3 (63.3–67.7) | 62.8 (62.7–63.2) |
| Quicksort | **54.0** (53.9–54.1) | 53.8 (53.7–54.2) | 59.6 (59.4–59.8) | 48.6 (48.3–49.0) | 48.6 (48.6–48.9) |
| CRC-32 | 47.8 (47.7–48.1) | 47.4 (47.4–48.0) | 47.3 (47.3–47.5) | 47.0 (46.9–47.5) | 47.3 (47.1–47.5) |

Without allocation, NetWasm takes 45% less time than Mono AOT on the
transaction's library work, 9% less on the quicksort and 3% less on n-body.
Desktop .NET runs the preallocated transaction and the quicksort faster than
either Wasm build, and every build, Mono AOT's included, is within 1.7% on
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
| `async-completed` | 0.83 (0.83–0.93) | 0.88 (0.87–0.91) | 18.4 (18.4–18.7) | **0.47** (0.46–0.49) | 0.81 (0.81–0.92) |
| `async-valuetask-completed` | 0.61 (0.61–0.62) | **0.60** (0.59–0.60) | 21.1 (21.0–21.1) | 0.81 (0.81–0.93) | 1.12 (1.12–1.13) |
| `async-chain` | 0.32 (0.32–0.33) | **0.32** (0.32–0.33) | 19.7 (19.7–21.0) | 0.74 (0.73–0.77) | 1.15 (1.15–1.26) |
| `yield` | **7.60** (7.58–7.82) | 15.9 (15.9–16.3) | 25.3 (25.1–25.9) | 24.8 (18.9–27.5) | 22.8 (19.4–25.7) |
| `value-task-source` | **10.3** (10.3–10.7) | 20.4 (20.4–21.9) | 46.1 (45.8–47.8) | 36.7 (28.2–38.5) | 31.3 (30.5–39.0) |
| `ping-pong` | **13.7** (13.6–14.2) | 29.8 (29.5–31.8) | 35.3 (35.0–35.9) | 35.9 (28.1–40.3) | 24.2 (19.5–33.3) |
| `async-iterator` | 4.93 (4.92–5.12) | 5.23 (5.22–5.36) | 24.8 (24.8–24.9) | 9.23 (9.00–10.2) | **4.20** (4.02–4.41) |
| `when-all` | **15.6** (15.4–15.9) | 39.2 (39.1–39.7) | 36.1 (36.0–36.4) | 33.6 (31.3–36.7) | 32.0 (30.6–33.3) |
| `yield-chain` | **5.88** (5.87–5.91) | 13.5 (13.5–13.9) | 53.7 (53.2–54.3) | 14.7 (14.1–17.9) | 14.8 (14.2–18.5) |
| `exception-chain` | **4.05** (4.04–4.16) | 4.12 (4.10–4.18) | 439.8 (437.8–441.2) | 22.6 (22.1–23.1) | 9.19 (9.11–9.23) |
| `exception-chain-yield` | 7.89 (7.85–8.20) | 8.93 (8.89–9.38) | 201.0 (200.3–202.1) | 6.88 (6.65–7.68) | **3.59** (3.52–4.29) |
| `stream-copy` | **7.55** (7.52–7.61) | 13.2 (13.0–13.8) | 27.0 (26.9–27.3) | 8.84 (8.47–11.6) | 8.69 (8.31–9.08) |
| `read-lines` | 8.35 (8.31–8.43) | 15.2 (15.0–15.4) | 35.9 (35.5–36.5) | 7.49 (7.28–9.39) | **6.97** (6.78–10.0) |
| `read-exactly` | **8.79** (8.56–8.97) | 16.2 (16.1–16.5) | 34.5 (34.2–35.9) | 22.5 (20.3–26.9) | 14.9 (14.1–15.9) |
| `buffered-read` | 8.50 (8.47–8.56) | 15.0 (14.8–15.2) | 29.1 (28.8–29.6) | 7.34 (7.23–9.78) | **6.61** (5.95–9.13) |
| `stream-writer` | 8.44 (8.41–8.52) | 18.2 (17.9–18.6) | 23.1 (22.9–23.5) | 6.39 (6.31–7.51) | **5.70** (5.62–8.33) |
| `semaphore` | **7.80** (7.79–7.89) | 17.3 (17.1–17.7) | 16.4 (16.2–16.9) | 13.1 (12.7–14.8) | 10.1 (9.76–13.4) |
| `json-write` | 9.37 (9.10–9.46) | 11.3 (11.3–11.8) | 18.3 (18.0–18.9) | 9.08 (8.49–10.9) | **6.25** (6.17–7.01) |
| `json-read` | 8.53 (8.29–8.91) | 11.0 (10.9–11.7) | 19.7 (19.5–20.1) | 10.2 (9.79–10.5) | **5.92** (5.77–6.18) |
| `json-read-ready` | 10.3 (9.91–10.8) | 12.2 (12.1–13.0) | 19.4 (19.3–20.4) | 8.13 (8.02–8.28) | **4.45** (4.42–4.64) |
| `pipe` | **9.54** (9.26–9.79) | 15.5 (15.5–15.8) | 21.7 (21.5–22.0) | 17.0 (15.9–17.9) | 14.1 (8.67–15.7) |
| `channel` | **8.87** (8.82–9.12) | 17.2 (17.2–17.6) | 71.0 (70.6–71.9) | 23.5 (22.7–28.1) | 18.7 (11.8–20.0) |
| `deflate-read` | 9.55 (9.28–9.63) | 11.8 (11.8–12.3) | 18.4 (18.3–18.7) | 8.16 (7.92–9.41) | **7.16** (7.04–7.40) |

Across the 23 scenarios, NetWasm with NetWasmGC takes 0.64 of the desktop
JIT's time and 0.79 of desktop NativeAOT's (geometric means): less time than
the JIT in 15 scenarios and than NativeAOT in 13. It takes 0.18 of Mono AOT's
time, less in all 23. By workload, against NativeAOT, it takes 0.57 of the time
on the async patterns, 0.98 on CoreLib's loops and 1.14 on the libraries'.
Compact, the size-first default collector, takes up to 2.5 times as long on
the scenarios that suspend on every iteration. Every run's checksum matched
desktop .NET's.

The async patterns' NetWasmGC module is 242,653 bytes (47,440 with Brotli-11),
against Mono AOT's 8,645,373 (1,771,847).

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
| Async | 171 | 0.12 | 0.74 |
| NetWasm workloads | 10 | 0.46 | 0.81 |
| Runtime | 384 | 0.40 | 0.72 |
| Math | 96 | 0.75 | 1.23 |
| `System.Memory` spans | 370 | 0.42 | 1.59 |
| `System.Numerics` vectors | 770 | 0.28 | 2.32 |
| `System.Runtime.Intrinsics` | 588 | 0.20 | 1.88 |
| All | 2,389 | 0.28 | 1.54 |

Five cases never use what they compute, and Mono AOT's LLVM removes their work
and times an empty loop. They are left out of the NetWasm / Mono AOT means;
counting them, the overall ratio is 0.29.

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

- **NetWasm:** 0.16.0, `NetWasmOptimization=O3` and `NetWasmOptimizerConverge=true`,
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
  --feed <empty-directory> 0.16.0 --output <new-directory> \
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
