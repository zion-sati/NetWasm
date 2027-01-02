# Size measurements and methodology

## C# with precise GC: less than half Rust's size profile

The measured Release/Oz `Console.WriteLine(42)` WASI 0.3 component is
**26,700 bytes (26.1 KiB)** with the default precise Compact collector, or
**11,744 bytes with Brotli quality 11**. The same print-`42` workload with
Rust 1.100.0's size-oriented profile produces a **63,528-byte** WASI 0.3
component, or **19,519 bytes with Brotli quality 11**. NetWasm is **36,828 bytes
(58.0%) smaller raw** and **7,775 bytes (39.8%) smaller compressed**, including
its linked runtime and reachable precise-GC support.

These NetWasm figures were reproduced using the released 0.18.0 SDK and template
packages from NuGet.org. All four collector variants execute and print `42`.
The retained Rust reference uses
the exact toolchain and Cargo profile documented below; it is not a claim about
the smallest possible Rust binary.

### Workload and reproduction

```csharp
using System;

Console.WriteLine(42);
```

Use the canonical assembly name `NetWasmApp` for exact-size reproduction.
Assembly identity participates in deterministic method/type ordering, so
renaming an otherwise identical assembly can change encoded index bytes.
The released-package reproduction ran on macOS arm64 under Wasmtime 50.0.1.

The ordinary released-SDK reproduction is:

```sh
dotnet new install NetWasm.Templates@0.18.0
dotnet new netwasm-app -n NetWasmApp
cd NetWasmApp
dotnet restore
dotnet publish -c Release -p:NetWasmOptimization=Oz -o publish/local
dotnet run -c Release -p:NetWasmOptimization=Oz
wc -c publish/local/NetWasmApp.wasm
wasmtime run publish/local/NetWasmApp.wasm
```

The application prints `42`. The SDK restores its host tools through NuGet;
ordinary SDK users do not need a maintainer Emscripten installation.

### Collector selection and compression

| Collector | Uncompressed component | Brotli quality 11 |
| --- | ---: | ---: |
| Compact (default) | 26,700 bytes | 11,744 bytes |
| NetWasmGC | 28,946 bytes | 12,760 bytes |
| NetWasmGen | 32,136 bytes | 14,111 bytes |
| Bump | 20,155 bytes | 8,908 bytes |

These are complete optimized components for the same application and command
WIT, not isolated collector sizes. Brotli uses generic mode with `lgwin=22`.
All three components execute and print `42`; default, explicit Compact and a
switch back to Compact produce identical final bytes. See
[Choosing a garbage collector](runtime-garbage-collection.md) for tradeoffs and
the `NetWasmGarbageCollector` setting.

From a source checkout with the pinned maintainer tools:

```sh
bash eng/measure-console42-size.sh /absolute/new/evidence --compare-collectors
```

The maintainer script validates and executes its collector comparison and
records sizes and hashes. Ordinary consumers use the SDK commands above.
Optional rich exception diagnostics are absent from the Release artifact.

The figures exclude the host engine, JavaScript hosting/transpilation files,
deployment manifests and optional sidecars. They are neither whole-browser
deployment sizes nor startup, memory-use or performance scores. Exact size
depends on workload, assembly identity, package version and toolchain.

## Blazor WebAssembly AOT: printing `42`

Measured on 2026-09-30 on macOS arm64, using separate clean projects with
identical source and no inherited bin/obj output. Both apps have an empty root
component. They print `42` and start the ordinary Blazor browser host.

| Build | .NET SDK | Runtime / WebAssembly package | Native runtime Wasm bytes | All loaded Wasm bytes |
| --- | --- | --- | ---: | ---: |
| .NET 10 | 10.0.401 | 10.0.9 | 9,474,625 | 12,276,684 |
| .NET 11 RC1 | 11.0.100-rc.1.26425.128 | 11.0.0-rc.1.26425.128 | 11,726,126 | 15,289,241 |

The .NET 10 project used the already-installed workload 10.0.301.1, pinned
through `sdk.workloadVersion` in its project-local global.json. The .NET 11
project used its matching RC1 workload. Both published in Release with these
explicit settings:

```xml
<Project Sdk="Microsoft.NET.Sdk.BlazorWebAssembly">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <RunAOTCompilation>true</RunAOTCompilation>
    <PublishTrimmed>true</PublishTrimmed>
    <TrimMode>full</TrimMode>
    <InvariantGlobalization>true</InvariantGlobalization>
    <WasmStripILAfterAOT>true</WasmStripILAfterAOT>
    <WasmNativeStrip>true</WasmNativeStrip>
    <WasmNativeDebugSymbols>false</WasmNativeDebugSymbols>
    <EmccCompileOptimizationFlag>-Oz</EmccCompileOptimizationFlag>
    <EmccLinkOptimizationFlag>-Oz</EmccLinkOptimizationFlag>
    <OverrideHtmlAssetPlaceholders>true</OverrideHtmlAssetPlaceholders>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Microsoft.AspNetCore.Components.WebAssembly"
                      Version="10.0.9" />
  </ItemGroup>
</Project>
```

Name the project `Blazor42.csproj`. For the .NET 11 reproduction, change the
TFM to `net11.0` and the package version to `11.0.0-rc.1.26425.128`.
Select the SDK versions above in separate global.json files. The .NET 10
file used:

```json
{
  "sdk": {
    "version": "10.0.401",
    "rollForward": "disable",
    "workloadVersion": "10.0.301.1"
  }
}
```

For .NET 11, select `11.0.100-rc.1.26425.128` with `rollForward: disable`
and omit `workloadVersion`. Install the matching `wasm-tools` workload if it
is not already available.

`Program.cs`:

```csharp
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Blazor42;

Console.WriteLine(42);
var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
await builder.Build().RunAsync();
```

`App.razor` contains only a Razor comment, so it renders no UI:

```razor
@* Empty root: this app only writes 42 to the console. *@
```

`wwwroot/index.html`:

```html
<!doctype html>
<html lang="en">
<head>
  <meta charset="utf-8">
  <title>Blazor AOT 42</title>
  <base href="/">
  <link rel="preload" id="webassembly">
  <script type="importmap"></script>
</head>
<body>
  <div id="app">Loading</div>
  <script src="_framework/blazor.webassembly#[.{fingerprint}].js"></script>
</body>
</html>
```

Publish each clean project:

```sh
dotnet publish Blazor42.csproj -c Release -o publish --source https://api.nuget.org/v3/index.json
```

Sum the raw `*.wasm` files under `publish/wwwroot/_framework`, excluding
`.br` and `.gz` copies. The .NET 10 build contains 32 Wasm files; .NET 11
contains 36. Chromium verification confirmed that all of those files were
loaded, their uncompressed response lengths matched the published totals,
`42` appeared in the console, the empty component rendered, and no browser
errors occurred.

Relative to the 26,700-byte NetWasm component, these retained
Blazor Wasm payloads are about 460x and 573x as large. The Blazor builds were
measured on the date above. KiB means 1,024 bytes; MiB means 1,048,576 bytes.
Neither total includes JavaScript, HTML or the host engine.

This is [Mono WebAssembly AOT](https://learn.microsoft.com/en-us/aspnet/core/blazor/webassembly-build-tools-and-aot?view=aspnetcore-10.0),
with [IL stripping](https://learn.microsoft.com/en-us/aspnet/core/blazor/performance/webassembly-runtime-performance?view=aspnetcore-10.0),
rather than CoreCLR Native AOT. The Blazor outputs use a JavaScript browser
host; NetWasm produces a WASI 0.3 component. These measurements describe
the tested app and settings, not a minimum size for every .NET Wasm app or a
comparison of equivalent UI frameworks.

## Rust: a footprint reference, not a GC comparison

The [Rust target documentation](https://doc.rust-lang.org/rustc/platform-support/wasm32-wasip3.html)
describes `wasm32-wasip3` as a Tier 2 target whose output is a WASI 0.3
component, and Rust 1.100.0 distributes its standard library. NetWasm's
component targets WASI 0.3 as well, so the local runs below compare
uncompressed final components of the same kind, not a Rust core module against
a wrapped C# program. Rust's `wasm32-wasip2` builds, which produce WASI 0.2
components, are listed for context.

For the numeric-output workload, the Rust source is:

```rust
fn main() {
    println!("{}", 42);
}
```

| Toolchain and build | Final component | Brotli 11 |
| --- | ---: | ---: |
| NetWasm, Release/Oz, Compact (WASI 0.3) | 26,700 bytes | 11,744 bytes |
| Rust 1.100.0, `wasm32-wasip3`, ordinary Cargo release | 102,875 bytes | 29,450 bytes |
| Rust 1.100.0, `wasm32-wasip3`, size-oriented profile below | 63,528 bytes | 19,519 bytes |
| Rust 1.100.0, `wasm32-wasip2`, ordinary Cargo release | 89,908 bytes | 26,245 bytes |
| Rust 1.100.0, `wasm32-wasip2`, size-oriented profile below | 53,382 bytes | 16,725 bytes |
| Rust 1.100.0, `wasm32-wasip2`, size profile with wasm-opt run by hand (below) | 41,185 bytes | 14,523 bytes |

Every artifact executed and printed `42` under Wasmtime 50.0.1 and passes
wasm-tools 1.256.0 validation. These are artifact-size observations, not a
cross-engine performance comparison.

This is a deliberately small console-output workload, not a language-wide
ranking or a claim that NetWasm matches the smallest possible Rust binary.
Rust does not bundle a tracing GC here; NetWasm does. The different runtime
features, standard-library coverage and optimization defaults matter.

### Reproduce the Rust runs

Install the pinned Rust toolchain without changing your default:

```sh
rustup toolchain install 1.100.0 --profile minimal --target wasm32-wasip3 --target wasm32-wasip2
```

Create a Cargo binary project with the source above and this `Cargo.toml`:

```toml
[package]
name = "console42"
version = "0.0.0"
edition = "2021"

[profile.small]
inherits = "release"
opt-level = "z"
lto = true
codegen-units = 1
panic = "abort"
strip = "symbols"
```

Build and measure separate output directories:

```sh
for target in wasm32-wasip3 wasm32-wasip2; do
  cargo +1.100.0 build --release --target $target --target-dir target
  cargo +1.100.0 build --profile small --target $target --target-dir target
done
wc -c target/wasm32-wasip3/release/console42.wasm target/wasm32-wasip3/small/console42.wasm
wc -c target/wasm32-wasip2/release/console42.wasm target/wasm32-wasip2/small/console42.wasm
```

See [Cargo's profile documentation](https://doc.rust-lang.org/cargo/reference/profiles.html)
for optimization, LTO, panic and stripping semantics. These runs use the
toolchain's distributed standard library, not a custom size-optimized
standard-library rebuild.

### Rust with wasm-opt run by hand

NetWasm runs Binaryen's wasm-opt inside every build. Rust's builds do not, and
their output is already a component, which wasm-opt does not accept. For
`wasm32-wasip2`, linking the core module alone, optimizing it and re-encoding
the component works:

```sh
RUSTFLAGS="-C link-arg=--skip-wit-component" \
  cargo +1.100.0 build --profile small --target wasm32-wasip2 --target-dir target-core
wasm-opt -Oz --converge \
  --enable-bulk-memory --enable-bulk-memory-opt --enable-call-indirect-overlong \
  --enable-nontrapping-float-to-int --enable-sign-ext --enable-mutable-globals \
  --enable-multivalue --enable-reference-types \
  target-core/wasm32-wasip2/small/console42.wasm -o core.wasm
wasm-tools component new core.wasm -o component.wasm
wasm-tools strip --all component.wasm -o console42.wasm
```

The result is 41,185 bytes (14,523 with Brotli-11) and prints `42`: smaller
than Rust's own WASI 0.3 output, and still larger than NetWasm's ordinary
publish. wasm-opt is Binaryen version 132 and wasm-tools is 1.256.0. The
feature flags are the ones Rust's output uses.

The same route does not yet work for `wasm32-wasip3`: the component that
`wasm-tools component new` re-encodes from the `wasip3` core module validates
but traps in Wasmtime 50.0.1 with an out-of-bounds memory access, with or
without wasm-opt, so it has no row above.

### What the 2025 table actually establishes

[RIoT Secure's October 2025 experiment](https://www.riotsecure.com/blog/wasm_binary_size_in_high_Level_languages)
reports 86,254 bytes for Rust 1.90.0 `wasm32-wasip2` Hello World and
110,084 bytes for TinyGo 0.39.0. A local Rust 1.90.0 project named
`hello_world`, with `println!("Hello World")` and ordinary Cargo release,
produces 86,269 bytes and executes successfully. That confirms the reported
scale, not the exact published byte count.

The article does not supply a complete Cargo project or artifact hashes, and
some printed code snippets contain syntax errors. Its other rows also mix
Preview 1 core modules with the Rust Preview 2 component. Do not present that
table as a fully reproduced, equivalent-target ranking.

## Broader Wasm footprint comparison

Kotlin and TinyGo provide broader language/runtime context. All four locally
reproduced programs print `42` through WASI and use size-oriented builds. They
are **not equivalent deployment formats or collector boundaries**:

| Build | Artifact | Raw bytes | Brotli 11 | Collector boundary |
| --- | --- | ---: | ---: | --- |
| NetWasm Release/Oz, Compact | WASI 0.3 component | 26,700 | 11,744 | Precise Compact GC included in the artifact |
| Rust 1.100.0 size profile | WASI 0.3 component | 63,528 | 19,519 | No tracing GC in this workload |
| Rust 1.100.0 size profile, for context | WASI 0.2 component | 53,382 | 16,725 | No tracing GC in this workload |
| Kotlin 2.4.0 production `wasmWasi` | WASI Preview 1 core module | 79,293 | 22,655 | WasmGC supplied by the host engine, not the artifact |
| TinyGo 0.39.0 `fmt.Println(42)` | WASI Preview 1 core module | 93,043 | 26,931 | Precise GC configured |

Brotli uses quality 11, generic mode and `lgwin=22` for every artifact.
TinyGo uses `-target=wasi -opt=2 -no-debug`; its
[`wasi` alias](https://github.com/tinygo-org/tinygo/blob/v0.39.0/targets/wasi.json)
selects [`wasip1`, with precise GC configured](https://github.com/tinygo-org/tinygo/blob/v0.39.0/targets/wasip1.json).

All four artifacts execute and print `42`; each passes `wasm-tools validate`.
These are console-output footprint tests, not allocation stress tests or
demonstrations of a collection cycle. Runtime configuration does not mean that
every possible runtime operation survives reachability trimming.

### Where the collector lives

NetWasm bundles its collector into the application Wasm and uses typed heap
descriptors and exact compiler-maintained roots. Kotlin/Wasm uses the engine's
WasmGC implementation instead: the 79,293-byte module does not contain a
standalone collector. Neither figure includes the host engine.

The component sizes above include reachable runtime and application code as
well as the collector. They do not establish an isolated GC size.

### Kotlin

The source is `fun main() { println(42) }`, compiled directly to Wasm using
JetBrains' official Kotlin/Wasm compiler, not JVM bytecode. The Gradle 9.5.1
project uses OpenJDK 26.0.1 for build tooling, Kotlin Multiplatform plugin
2.4.0, Maven Central and
`wasmWasi { nodejs(); binaries.executable() }`:

No JVM is required to run the resulting artifact.

```sh
gradle --no-daemon compileProductionExecutableKotlinWasmWasi
wasmtime run build/compileSync/wasmWasi/main/productionExecutable/kotlin/console42.wasm
```

The root project is named `console42`, with the source in
`src/wasmWasiMain/kotlin/Main.kt`. The official
[Kotlin WASI guide](https://kotlinlang.org/docs/wasm-wasi.html) documents Preview
1 for this target, while [Kotlin's configuration reference](https://kotlinlang.org/docs/wasm-configuration.html)
describes its engine WasmGC requirement. The collector is not bundled into the
79,293-byte module. No Preview 2 adapter or component envelope was added.

### TinyGo

The source is:

```go
package main

import "fmt"

func main() {
    fmt.Println(42)
}
```

Build with the official TinyGo 0.39.0 toolchain:

```sh
tinygo build -target=wasi -opt=2 -no-debug -o console42.wasm main.go
wasmtime run console42.wasm
```

The retained run used the official `tinygo/tinygo:0.39.0` image, whose manifest
digest was `sha256:0e51d243c1b84ec650f2dcd1cce3a09bb09730e1134771aeace2240ade4b32f5`.
No Preview 2 adapter or component envelope was added.

## What a page downloads

These are whole downloads of apps that a page opens: the program, its names file
and the JavaScript that runs it, without the page's own HTML. Release, `Oz`, the
Compact collector unless the row says otherwise. Brotli is quality 11, for each file
on its own.

| App | Before, raw | Before, Brotli | 0.19.0, raw | 0.19.0, Brotli |
| --- | ---: | ---: | ---: | ---: |
| One export that adds two integers | 67,976 | 24,685 | 30,324 | 12,021 |
| The same with the Bump collector | 59,620 | 21,093 | 23,789 | 9,213 |
| A command that writes two lines and can throw | 80,592 | 28,647 | 50,366 | 19,501 |
| Exports that use files, `async`, exceptions and the console | 420,990 | 104,483 | 311,258 | 88,284 |

"Before" is a 0.19.0 development build without the changes that let an app leave out
what it does not use. The first call of `mount()` downloads 7,041 more bytes, 2,023
with Brotli, in an app that uses files.

## Calls on `object` in larger programs

The compiler sees the whole program, so a virtual call on `object` (`Equals`,
`GetHashCode` or `ToString`) can reach every type the program allocates, and
each value type's default `Equals` and `GetHashCode` is a case of its own. In a
program of a few hundred types, a dictionary keyed by `object`, string
formatting and similar code carry dozens of such calls. Under `Oz`, `Os` and
`O0`, a call with many targets calls one shared body for its method, which
holds the only copy of that dispatch; in a program that uses `HttpClient`,
this removes about a fifth of the module. `O1` to `O3` keep each call's own
dispatch, which saves a call per invocation.

## JSON is not one fixed cost

Earlier isolated Release/wasm32 **core-module** measurements of the selected
System.Text.Json workloads produced:

| Workload | Whole core module |
| --- | ---: |
| No JSON, matched baseline | 54,230 bytes |
| JsonDocument parsing | 670,270 bytes |
| Source-generated serialization only | 1,328,195 bytes |
| Typed source-generated deserialization only | 2,741,193 bytes |
| Serialization and typed deserialization | 3,475,533 bytes |

These are historical scenario measurements, not current component sizes,
not incremental package costs, and not minimum sizes for arbitrary JSON
programs. Do not compare their 54,230-byte baseline directly with the current
26,700-byte Compact component. `JsonDocument` is also not the mutable `JsonNode` API.

The useful result is granularity: choosing a different JSON workload retains
a different closure. Adding a package reference alone is not the same thing
as exercising every implementation in it.

### Many types in a JSON context

NetWasm compiles generic code separately for each type, and `System.Text.Json`
needs a lot of it for every type in a `JsonSerializerContext`: its converters,
property infos and type infos. In one application with 325 such types it was about
half of all methods. It adds to the build time as well as to the module, most of
all in a `Debug` build.

- List only the types you serialize. Each `[JsonSerializable]` type also brings
  in the types of its properties.
- Build at `Oz`, the default for a release, or at `Os`. There the copies of a
  function [share one body](optimization.md#similar-functions), which makes the
  module much smaller before compression and 0.4% to 10% smaller after it. At
  `O1` to `O3`, `NetWasmOptimizerMergeSimilarFunctions=true` does the same.
- For the few types that matter most, read and write them yourself with
  `Utf8JsonReader` and `Utf8JsonWriter`. Their code is not generic, so all types
  share it.

Component sizes of a generated program, NetWasm 0.19.0 at `Oz`, with
`NetWasmOptimizerMergeSimilarFunctions=false` and with the default:

| Types in the context | Separate | Merged | Separate, Brotli 11 | Merged, Brotli 11 |
| ---: | ---: | ---: | ---: | ---: |
| 20 | 1,583,843 | 1,212,725 | 249,746 | 248,730 |
| 60 | 3,267,900 | 1,890,685 | 317,087 | 306,328 |
| 325 | 19,587,929 | 4,776,160 | 709,237 | 636,424 |

## Optional data and diagnostics

Timezone data is an explicit deployment sidecar rather than an embedded
database in each application Wasm. UTC needs no timezone database; selected
local-time behavior requires the matching asset and host capabilities. See
[timezone assets](timezone-assets.md).

Debug builds enable managed stack-trace instrumentation and its method-symbols
sidecar. Release omits both unless requested with
`NetWasmManagedStackTrace=true`. Type names live in a type-symbols sidecar too,
so a program carries none and pays nothing for one `GetType().Name`. Neither adds
general reflection. See the
[SDK quickstart](sdk-quickstart.md) and
[managed stack-trace contract](support-status.md#managed-stack-traces).
