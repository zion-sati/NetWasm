<p align="center"><img src="docs/images/netwasm-logo-slanted.svg" alt="NetWasm logo" width="112"></p>

# NetWasm

**Independent .NET for WebAssembly and WASI.**<br>
Write C#. Use your NuGet packages. Deploy small, standalone Wasm.

NetWasm is an independent compiler, CoreLib, runtime and SDK that compiles C#
and .NET CIL directly to WebAssembly: one `.wasm` file holding your program, the
parts of .NET it uses and a garbage collector. It does not carry the desktop
CLR, Mono, `dotnet.js` or application DLLs into production. It is a compiler,
not a UI framework: for browser UI, call the DOM from C# or use
[NetWasm.UI](https://github.com/matengo/NetWasm.UI), one of the fastest UI
frameworks in the
[js-framework-benchmark](https://krausest.github.io/js-framework-benchmark/current.html).

[![Star NetWasm on GitHub](https://img.shields.io/github/stars/zion-sati/NetWasm?style=for-the-badge&logo=github&label=Star%20NetWasm)](https://github.com/zion-sati/NetWasm)
[![Publication](https://img.shields.io/github/actions/workflow/status/zion-sati/NetWasm/release.yml?label=publish&event=release)](https://github.com/zion-sati/NetWasm/actions/workflows/release.yml)
[![Compiler coverage](https://img.shields.io/endpoint?url=https%3A%2F%2Fraw.githubusercontent.com%2Fzion-sati%2FNetWasm%2Fbadges%2Fcoverage-badge.json)](https://github.com/zion-sati/NetWasm/actions/workflows/release.yml)
[![License: Community + MIT](https://img.shields.io/badge/license-Community%20%2B%20MIT-blue)](docs/licensing.md)

[Compile C# to WebAssembly](https://www.netwasm.com/compile-csharp-to-webassembly/) ·
[Try it in the browser](https://playground.netwasm.com/) ·
[Get started](#get-started) ·
[See supported APIs](docs/support-status.md) ·
[Read the documentation](docs/README.md)

> **Pre-1.0, usable today.** Packages are on NuGet.org, and every release passes
> NetWasm's full compiler test suite. A minor release can still change APIs and
> build output, and its notes list every breaking change. Everything you deploy
> (CoreLib, the runtime, the JavaScript host) is MIT; the compiler is free for
> individuals, open source, education and organizations with fewer than 250
> employees and under USD 10 million in revenue. See [License](#license).

## Is it a fit?

| Good fit | Not a fit |
| --- | --- |
| C# logic in a web page or a Web Worker, called from JavaScript | Run-time reflection over members, `dynamic` and loading assemblies at run time, which NetWasm leaves out by design: compiling only the code a program can reach is what keeps it small |
| HTTP services and functions for WASI hosts such as Wasmtime, Spin and wasmCloud | Libraries built on run-time reflection, such as Entity Framework |
| Command-line tools and plugins that run in a sandbox | ASP.NET Core, whose shared framework NetWasm does not provide |
| NuGet packages whose reachable code avoids run-time reflection: 56 of 100 popular packages run unchanged | Managed threads, parallel work and child processes |

## Get started

Install the [.NET SDK](https://dotnet.microsoft.com/download/dotnet/10.0),
10.0.303 or newer, then:

```sh
dotnet new install NetWasm.Templates
dotnet new netwasm-app -n Hello
cd Hello
dotnet run
```

It prints `42`. `dotnet publish -c Release -o publish/local` writes `Hello.wasm`,
which any WASI 0.3 host runs, and a launcher for Node.js:

```sh
wasmtime run publish/local/Hello.wasm
node publish/local/netwasm.host.mjs
```

For a web page, add `--host page` to `dotnet new`; `dotnet run` then serves the
page on `http://localhost:5080/`. The first restore downloads the compiler, the
linker and Binaryen for your machine as a NuGet package, so there is nothing
else to install. [Getting started](docs/getting-started.md) goes step by step.

## Quick look

It is ordinary C#. A page's C# exports methods to JavaScript and imports
JavaScript functions, with .NET's own attributes:

```csharp
using System.Runtime.InteropServices.JavaScript;

public static partial class PageExports
{
    [JSImport("show", "app.host")]
    private static extern void Show(string message);

    [JSExport("greet")]
    public static string Greet(string name)
    {
        var message = $"Hello, {name}, from C#.";
        Show(message);
        return message;
    }
}
```

The build turns it into a typed JavaScript module for the page:

```js
import { open } from "./browser/Hello.mjs";

const app = await open();
app.greet("browser"); // runs the C# above, which calls show() on the page
```

and `show` is your own JavaScript, with the DOM at hand:

```js
export function show(message) {
  document.querySelector("#result").textContent = message;
}
```

[JavaScript interop](docs/javascript-interop.md) ·
[Web Workers](docs/web-workers.md) ·
[HTTP services](docs/http-services.md) ·
[What a project can build](docs/project-kinds.md)

## Runtime async, faster than desktop .NET

.NET 11's runtime async drops the state machine C# writes for every async
method: the runtime suspends and resumes the method itself. NetWasm compiles
your async methods and .NET's own libraries this way, with nothing to set, in
the browser and under WASI. On .NET 11, Blazor WebAssembly runs on Mono,
which cannot run runtime-async methods
([dotnet/runtime#137984](https://github.com/dotnet/runtime/issues/137984)).

On 23 async workloads, from awaits and `Task.Yield` to channels, pipes,
streams, JSON and Deflate, NetWasm runs **about 1.7 times as fast as desktop
.NET 11's JIT** and **more than six times as fast as Mono AOT**. Desktop
compiles them with runtime async too, and its JIT runs optimized code from the
first call. Share of the other runtime's time that NetWasm takes, geometric
mean, lower is faster:

| Async workload | Scenarios | Mono AOT | Desktop .NET 11 JIT | Desktop .NET 11 NativeAOT |
| --- | ---: | ---: | ---: | ---: |
| Awaits, yields, `WhenAll`, iterators, exceptions | 11 | 0.08 | 0.48 | 0.58 |
| CoreLib's stream loops and `SemaphoreSlim` | 6 | 0.25 | 0.69 | 0.82 |
| JSON, pipes, channels and Deflate | 6 | 0.34 | 0.72 | 1.00 |
| All | 23 | **0.16** | **0.59** | **0.73** |

Five thousand exceptions, each thrown ten async methods down and caught at the
top, take 4.1 ms, against 9.1 ms on desktop NativeAOT and 444 ms on Mono AOT. Across the 171
async micro-benchmarks, NetWasm takes 0.68 of desktop's time and 0.11 of Mono
AOT's. [Every scenario, and how it was measured](docs/performance.md#async)

## C# at less than half Rust's Wasm size

**NetWasm + precise GC: 26,700 bytes**<br>
**Rust 1.100.0 size-oriented profile: 63,528 bytes**

For the same print-`42` workload, NetWasm's result includes the runtime and
precise Compact garbage collector. Both artifacts are standalone WASI 0.3
components, built the way a developer gets them out of the box: each
toolchain's standard library and ordinary build, with no hand-added tools.

**58.0% smaller raw. 39.8% smaller with Brotli-11.**

![Wasm footprint landscape with raw and Brotli-11 sizes. NetWasm with precise GC is 26,700 raw and 11,744 compressed bytes; Rust is 63,528 and 19,519; Rust's WASI 0.2 build, shown for context, is 53,382 and 16,725; Kotlin/Wasm is 79,293 and 22,655; TinyGo is 93,043 and 26,931. NetWasm and Rust are the matched WASI 0.3 comparison; Kotlin and TinyGo are contextual Preview 1 references.](docs/images/wasm-footprint-26700.svg)

| Toolchain | Raw Wasm | Brotli 11 | Comparison role |
| --- | ---: | ---: | --- |
| **NetWasm, Compact GC** | **26,700 B** | **11,744 B** | WASI 0.3 component; precise GC included |
| Rust 1.100.0, size profile | 63,528 B | 19,519 B | Matched WASI 0.3 component reference |
| *Rust 1.100.0, size profile* | *53,382 B* | *16,725 B* | *WASI 0.2 component, for context* |
| Kotlin 2.4.0 `wasmWasi` | 79,293 B | 22,655 B | P1 context; GC supplied by the host engine |
| TinyGo 0.39.0 | 93,043 B | 26,931 B | P1 context; precise GC configured |

NetWasm's figure is the template's default Release publish; Rust's adds Cargo's
documented size settings. A real program is bigger and still one file: the
[HTTP service](docs/http-services.md) template, with .NET's HTTP stack, is a
995,978-byte component, 239,083 bytes with Brotli, that `wasmtime serve` runs
as it is. [Sources, settings and reproduction](docs/size-and-methodology.md)

### And without a runtime, the size of Rust's `no_std`

[Barebones C#](docs/barebones.md), experimental in 0.19, is C# syntax with C++'s
rules: you free what you make with `new`, and there is no core library and no
garbage collector. The module is then the program alone, and adding two numbers
takes 55 bytes, as it does in Rust, and in C++ after `wasm-opt`:

| Program | C# | Rust `no_std` | Rust, then `wasm-opt` | C++ | C++, then `wasm-opt` |
| --- | ---: | ---: | ---: | ---: | ---: |
| Add two numbers | 55 B | 55 B | 55 B | 62 B | 55 B |
| Add up structs in a loop | 81 B | 76 B | 76 B | 83 B | 76 B |
| Test a string for null | 58 B | 58 B | 58 B | 65 B | 58 B |
| CRC-32 and an integer list parser | 334 B | 352 B | 322 B | 354 B | 329 B |
| A linked list with `new` and `Delete` | 2,171 B | 2,695 B | 2,137 B | 2,638 B | 2,093 B |
| Print `42` through WASI Preview 1 | 186 B | 196 B | 182 B | 203 B | 178 B |
| The same as a WASI 0.3 component | 1,949 B | 2,004 B | 1,922 B | 1,997 B | 1,904 B |

These are raw sizes: Rust 1.101.0 and Clang 24 at the smaller of `z` and `s`,
with LTO, without panics or exceptions and with symbols stripped, against an
ordinary Release publish. [Programs, flags and gzip sizes](docs/barebones.md#size-beside-rusts-no_std-and-c)

## Your NuGet packages, native ones included

A NetWasm project targets `net10.0-netwasm` or `net11.0-netwasm`, .NET platform
target frameworks like Blazor's `net10.0-browser`. NuGet restores each
package's newest build for that .NET or earlier, or for .NET Standard, as it
does for any .NET project, so a package needs no NetWasm build of its own. Of
100 of the
most-downloaded nuget.org packages that ship a .NET Standard build, **56 run
their README quick start unchanged**, printing exactly what desktop .NET
prints: Azure.Core, the AWS SDK's core, MSAL, CsvHelper, MongoDB.Driver, gRPC's
client, RabbitMQ.Client, Open XML SDK, BouncyCastle, SSH.NET and
HtmlAgilityPack among them. Most of the rest stop on run-time reflection, which
NetWasm leaves out to keep programs small, and several have a source-generated
replacement that runs.

Packages that carry native code come along too. The static archives SkiaSharp
and HarfBuzzSharp ship for .NET's WebAssembly SDKs link into the program as
they are, and **Avalonia 12's headless platform renders the same frame as on
desktop .NET**, through Skia, with no change to Avalonia.

[Every package's result and the replacements](docs/package-compatibility.md) ·
[How packages restore, and what stops them](docs/netstandard-libraries.md)

## JSON: use Odinson

For JSON we recommend [Odinson](https://github.com/zion-sati/Odinson), from
NetWasm's author. Put `[Json]` on a type, and a source generator writes its
parser and writer:

```csharp
using Odinson;

var order = Order.FromJson("""{"Id":7,"Customer":"Freya","Total":12.5}""")!;
Console.WriteLine(order.ToJson());

[Json]
public partial record Order(int Id, string Customer, decimal Total);
```

It reads UTF-8 where it is and brings no converters or metadata along, so a
program with Odinson is **four to five times smaller** than with
System.Text.Json's source generator. The same program, complete, with NetWasm
0.18.1:

| Reads and writes | System.Text.Json | Odinson |
| --- | ---: | ---: |
| 10 record types, `Oz` | 1,342 KB | **329 KB** |
| 30 record types, `Oz` | 2,018 KB | **387 KB** |
| 10 record types, `O3` | 2,763 KB | **691 KB** |
| 30 record types, `O3` | 4,371 KB | **901 KB** |

It is faster too, and the same code runs on desktop .NET 10 and later. .NET's
System.Text.Json with source generation ships with NetWasm and keeps working;
[what is different](https://github.com/zion-sati/Odinson/blob/main/docs/from-system-text-json.md)
helps you choose or move. [How the sizes were measured](https://github.com/zion-sati/Odinson#a-fraction-of-the-size)

## Three times as fast as Mono AOT

Across 2,391 micro-benchmark cases, dotnet/performance's and NetWasm's own,
NetWasm runs **three times as fast as Mono AOT** (geometric mean), compiled
from the same C# and run by the same Wasmtime, and at about the speed of
desktop .NET 11's JIT, which runs native code outside any sandbox. The timing
loop calls every case the same way on every runtime, so these figures compare
the cases themselves; an earlier loop called them through a delegate, which
costs each runtime differently.
[How each case is called](docs/performance.md#how-the-timing-loop-calls-a-case) ·
[Every case](docs/micro-benchmarks.md)

A real application too: David Fowler's [DoomSharp](https://github.com/davidfowl/doomsharp)
renders about 1.5 times as fast as its Mono AOT build in the browser, from a
ninth of the download.

![DoomSharp in headless Chromium on an Apple M1 Max: rendering 120 frames, warmed up, takes 1,520 ms with NetWasm and 2,322 ms with its Blazor WebAssembly build, which is Mono AOT; the page downloads 0.42 MiB with NetWasm and 4.03 MiB with Mono AOT, every file compressed at Brotli quality 11, not counting the game's WAD. Lower is better.](docs/images/doomsharp-vs-mono-aot-1520.svg)

On allocation and garbage-collection workloads NetWasmGC is **2 to 5 times as
fast as Mono AOT**, and beats native code too:

| Workload | NetWasm, NetWasmGC | Mono AOT, .NET 11 | Desktop .NET 11 JIT | Desktop .NET 11 NativeAOT |
| --- | ---: | ---: | ---: | ---: |
| Full transaction | **25.3 ms** | 56.3 ms | 49.2 ms | 32.0 ms |
| Retained object graph | **4.3 ms** | 14.1 ms | 9.6 ms | 7.4 ms |
| UI churn | **4.9 ms** | 26.5 ms | 8.5 ms | 6.6 ms |

Medians of 15 runs on an Apple M1 Max, under Wasmtime 50.0.1, each checked
against desktop .NET's result. [Versions, settings and reproduction](docs/performance.md)

## Choose your garbage collector

Four collectors, one property. Compact, the default, is a size-first, precise,
non-moving mark-and-sweep collector; its name refers to implementation size,
not moving heap compaction. NetWasmGC trades a few kilobytes for faster
allocation and collection, and **NetWasmGen** adds generations to it. Every
tracing collector follows compiler-published roots and reference layouts,
without conservative scanning.
Compact keeps downloads and memory smallest, which suits browser apps and small
tools; for server-side workloads, such as services and batch jobs that keep a
large heap alive, choose NetWasmGC or NetWasmGen.

| Collector | Best fit | Raw component | Brotli 11 |
| --- | --- | ---: | ---: |
| **Compact (default)** | Small applications and low-churn UI | **26,700 B** | **11,744 B** |
| NetWasmGC | Higher allocation throughput; server-side workloads | 28,946 B | 12,760 B |
| **NetWasmGen** | A large live heap with short-lived garbage on top: **up to 3 times NetWasmGC's speed** | 32,136 B | 14,111 B |
| Bump | Bounded, one-shot jobs | 20,155 B | 8,908 B |

**NetWasmGen** is NetWasmGC with generations. Most of its collections look only
at the objects allocated since the last one and at the old objects the program
stored a reference into, so a program that keeps a large set of objects alive
while short-lived ones come and go runs **up to three times as fast** as under
NetWasmGC, and binary-trees 1.5 to 1.8 times as fast. Choose it for a service
answering requests against in-memory state, a game or simulation making garbage
every frame, or a compiler building and discarding trees; stay on NetWasmGC for
short runs and for data that dies all at once. Across 57 garbage-collection
programs it takes 0.93 of NetWasmGC's time.
[When to choose NetWasmGen](docs/runtime-garbage-collection.md#when-to-choose-netwasmgen)

Select a collector in the executable project's `.csproj`:

```xml
<PropertyGroup>
  <NetWasmGarbageCollector>NetWasmGen</NetWasmGarbageCollector>
</PropertyGroup>
```

The values are `Compact`, `NetWasm`, `NetWasmGen` and `Bump`; leaving the
property unset selects Compact. With any of the tracing collectors, a page, a
worker and a component's event loop collect while the program waits, so
collections land between interactions rather than inside them. Libraries remain
collector-neutral, and all four collectors are packaged for wasm32 and wasm64.
See [Choosing a garbage collector](docs/runtime-garbage-collection.md) for the
measurements, the tradeoffs and diagnostics.

## Built with NetWasm

| | Project | What it is | Why it stands out |
| --- | --- | --- | --- |
| **UI frameworks** | **[NetWasm.UI](https://github.com/matengo/NetWasm.UI)**<br>by Mattias Engman<br>[Website](https://matengo.github.io/NetWasm.UI/) | A signal-driven C# UI framework in the style of Solid and Svelte: components build their DOM once, and signals patch only the nodes that changed. | Ranks 18th of 187 frameworks in [js-framework-benchmark](https://krausest.github.io/js-framework-benchmark/current.html) (December 6, 2026), within 10% of hand-written JavaScript and ahead of every Vue, SolidJS, Svelte, Angular, React and Rust UI entry. **Over 4x faster than Blazor WebAssembly.** |
| | **[NetWasm.IMGUI](https://github.com/jburman/NetWasm.IMGUI)**<br>by Jeremy Burman<br>[Live samples](https://ambitious-mud-0ec34900f.8.azurestaticapps.net/) | An immediate-mode UI library that draws with WebGPU, with a Canvas 2D fallback: flex layout, text, input and widgets. | Each frame's drawing reaches the GPU in one `[JSImport]` call. Its samples include a Notepad clone, Space Invaders and DoomSharp. |
| | **[FUI-CS](https://github.com/zion-sati/fui-cs)**<br>by EffinDOM<br>[Live demo](https://fui-cs-demo.effindom.dev/) | The C# SDK for EffinDOM's retained-mode canvas UI. | Every route of its live demo is C# compiled to WebAssembly with NetWasm. |
| **Component libraries** | **[Dnet.NetWasm](https://github.com/ValdtechSSO/DnetNetWasmUI)**<br>by Datalnet<br>[Showcase](https://www.datalnet.com/netwasm/) | Datalnet's [Dnet.Blazor](https://github.com/ValdtechSSO/DnetBlazor) components on NetWasm.UI with no Blazor runtime, in preview: forms, overlays, date and time pickers, a tree, an admin layout, a data grid and an image editor, with themes. | Its data grid beats Infinite Table, AG Grid, MUI X and TanStack Table on [Infinite Table's own million-row benchmark](https://github.com/infinite-table/datagrid-performance-comparison) ([results](https://github.com/ValdtechSSO/DnetNetWasmUI/blob/main/artifacts/grid-performance/infinite-table/report.md)): **mounts 2.5–9x faster, sorts 4–13x faster and updates a sorted view 10–90x faster**, and runs a live feed at 120 fps, 4–21x their frame rate. |
| | **[BlaizioNw](https://github.com/james-j-li/blaizio-netwasm)**<br>by James Li<br>[Showcase](https://james-j-li.github.io/blaizio-netwasm/) | The [Blaizio](https://github.com/blaizio/blaizio) Blazor component library on NetWasm.UI, with no Blazor or Razor runtime: 77 components, a data grid for a million rows, a chart for 10 million points and a scheduler. | With a million rows, **BzDataGrid sorts 9–66x faster and filters 11–68x faster** than AG Grid, TanStack Table, Handsontable, Glide Data Grid, RevoGrid and Tabulator ([results](https://github.com/james-j-li/blaizio-netwasm/blob/HEAD/bench/results/grid-2026-12-08.md)). **BzPlot draws 10 million points 1.5–11x faster** than uPlot, Chart.js and ECharts ([results](https://github.com/james-j-li/blaizio-netwasm/blob/HEAD/bench/results/plot-2026-12-08.md)). |
| **Games** | **[DoomSharp](https://github.com/davidfowl/doomsharp)**<br>by David Fowler<br>[Play](https://doom-sharp.netwasm.com/netwasm/) · [Source](https://github.com/zion-sati/doomsharp) | A clean-room classic WAD game engine in C#, with a NetWasm browser build. | **Renders frames 1.4x faster than Mono AOT** in the browser and 1.7x faster under Wasmtime, with a 9x smaller download. |
| **Cloud and edge** | **[SharpFlare](https://github.com/sebastienros/SharpFlare)**<br>by Sébastien Ros<br>[Docs](https://sebastienros.github.io/SharpFlare/) | Cloudflare Workers in C#: an MSBuild SDK and a source generator turn a `[Worker]` class into a Wrangler-ready bundle, with bindings for KV, R2, D1, Queues, Durable Objects and the rest of the platform. | Workers from 55 KB gzipped. |
| **Event sourcing** | **[SekibanWasmRuntime](https://github.com/J-Tech-Japan/SekibanWasmRuntime)**<br>by J-Tech Japan<br>[Quickstart](https://github.com/J-Tech-Japan/SekibanWasmRuntime/blob/main/docs/quickstart.md#standalone-c-with-netwasm) | Runs [Sekiban](https://github.com/J-Tech-Japan/Sekiban)'s event projections, the C# or Rust code that turns events into state, as Wasm modules in a Wasmtime sandbox inside a .NET host. | Its standalone C# build compiles projections with NetWasm by default, and `dotnet new sekiban-wasm` starts a NetWasm projection. |

## What else it does

**C# 15** · **runtime async** · **JavaScript modules and Web Workers** · **native archives** · **WIT/WASI 0.3** ·
**HTTP/JSON/XML/Regex** · **TLS and HTTP/2** · **expression trees** · **reflection-free DI** ·
**TUnit/VSTest** · **Avalonia** · **code splitting** · **wasm64** · **four garbage collectors**

- Build, run, publish and test with the ordinary `dotnet` CLI, `dotnet test`
  included, with TUnit or VSTest.
- Use libraries built for the browser by .NET's SDK, their `[JSImport]` and
  `[JSExport]` methods included, and [draw on a Canvas](docs/dom-and-canvas.md)
  every animation frame.
- Link the [native archives](docs/static-native-interop.md) packages built by
  Emscripten ship, and marshal handles, strings and structs to native code as
  desktop .NET does.
- [Split a page's code](docs/code-splitting.md) into pieces the browser fetches
  the first time they run, as `import()` does in JavaScript frameworks.
- [Generate C# from WIT](docs/wit-bindings.md) and build components for any
  WASI 0.3 host.
- Use LINQ, HTTP, JSON, XML and regular expressions from the framework, with
  `SslStream`, HTTP/2 and `wss://` WebSockets where the host provides
  `wasi:tls`, and dependency injection, logging, options and configuration
  binding from [NetWasm.Libraries](https://github.com/zion-sati/NetWasm.Libraries).
- Write libraries for `net10.0-netwasm` and desktop .NET at once:
  `dotnet new netwasm-lib`.

## How it stays small

Roslyn produces CIL. NetWasm compiles the reachable program directly to Wasm,
specializes its generics and links only the runtime support it needs.

- **Closed-world compilation.** Unreachable code, imports and runtime features
  do not enter the artifact.
- **A smaller platform contract.** NetWasm supports portable APIs instead of
  reproducing every desktop runtime assumption.
- **No broad runtime reflection.** A program carries no type names; one that
  reads them loads them from a file beside it. Loading assemblies at run time
  and the `dynamic` keyword are outside the profile.
- **Generated boundaries.** JSON, DI, WIT and native interop use known contracts
  rather than run-time discovery.
- **Optional data and diagnostics.** Time zone data, rich stack traces and other
  deployment data are included only when selected.
- **One collector.** Only the chosen collector is linked.

[How it works](docs/how-it-works.md) ·
[How JSON and optional features affect size](docs/size-and-methodology.md#json-is-not-one-fixed-cost)

## Requirements

| | |
| --- | --- |
| .NET SDK | 10.0.303 or newer, including .NET 11; C# 15 needs the .NET 11 SDK |
| Build machines | Linux x64 and ARM64, macOS ARM64, Windows x64 and ARM64 |
| Browsers | Chrome and Edge 137, Firefox 131, Safari 18.4, or newer |
| WASI hosts | Wasmtime 50, Spin, wasmCloud and other WASI 0.3 hosts |
| Node.js | 24.15 or newer, when you host the output in your own Node.js |

[Compatibility and versioning](docs/compatibility.md)

## Documentation

- [Getting started](docs/getting-started.md) and the [SDK quickstart](docs/sdk-quickstart.md)
- [What a project can build](docs/project-kinds.md): programs, page and worker modules, HTTP services, components
- [Barebones C#](docs/barebones.md) (experimental): C# syntax, C++'s rules, without a core library or garbage collector
- [JavaScript interop](docs/javascript-interop.md), [DOM and Canvas](docs/dom-and-canvas.md) and [Web Workers](docs/web-workers.md)
- [HTTP services](docs/http-services.md) and [files, network and other host capabilities](docs/host-capabilities.md)
- [Packages and libraries](docs/netstandard-libraries.md) and the [most popular packages](docs/package-compatibility.md)
- [Native C libraries](docs/static-native-interop.md) and [WIT and components](docs/wit-bindings.md)
- [Garbage collectors](docs/runtime-garbage-collection.md) and [optimization](docs/optimization.md)
- [Publishing and deployment](docs/deployment.md), [security](docs/security.md) and [troubleshooting](docs/troubleshooting.md)
- [Configuration](docs/configuration.md), [support status](docs/support-status.md) and [every page](docs/README.md)

## Current boundary and the road to 1.0

NetWasm 1.0 means a useful, documented and stable smaller platform, not desktop
.NET in Wasm. Run-time reflection over members, `dynamic` and loading assemblies
at run time are left out by design and will stay out. Managed threading, child
processes and named-culture globalization are outside the profile too. Most
such operations still compile, and throw `PlatformNotSupportedException` when
they run. The normal portable output is a
wasm32 WASI 0.3 component; raw wasm32 and wasm64 modules serve JavaScript and
custom hosts.

Done: WASI 0.3, a fast incremental development loop, NuGet packages under
`net10.0-netwasm`, and runtime async. Next: globalization modes and optional
culture data, expression-tree completion, a stable platform and runtime
contract, and production diagnostics with broader host qualification.

[Supported APIs and limitations](docs/support-status.md) ·
[The 1.0 roadmap](docs/roadmap.md)

## Changelog

| Version | What's new |
| --- | --- |
| [0.19.0](docs/releases/0.19.0.md) | Faster LINQ, compiled together with the loop around it; vectorized array and span loops; regular expressions compiled at build time; barebones C# (experimental), as small as Rust's `no_std`; relaxed SIMD; native callbacks and `SetLastError`; JavaScript hosts generated for each program. |
| [0.18.1](docs/releases/0.18.1.md) | A fix for `wasi:http` services, whose responses 0.18.0 cut after 4 to 25 KB |
| [0.18.0](docs/releases/0.18.0.md) | .NET's `System.Formats.Tar`, `System.Net.ServerSentEvents` and `System.Threading.Tasks.Dataflow`; ADO.NET's current provider model; every `System.Text.Encodings.Web` encoder; faster `double.ToString`, iterators and encoders; less compiler memory on large programs. |
| [0.17.1](docs/releases/0.17.1.md) | Security release: .NET 11.0.1's servicing fixes (CVE-2026-136570, CVE-2026-128145) and the .NET SDK 11.0.101. |
| [0.17.0](docs/releases/0.17.0.md) | Code splitting: a page fetches parts of a program the first time they run; sorts and calls specialized for the arguments they are given; time zones as desktop .NET on Linux; JavaScript interop that compiles without a JavaScript host; almost 4 GiB of memory for `wasm32`; faster and smaller programs. |
| [0.16.1](docs/releases/0.16.1.md) | Large applications compile faster; a library's JavaScript modules reach every program that references it; .NET 11's `System.Text.Json` and primitive types; smaller programs. |
| [0.16.0](docs/releases/0.16.0.md) | Runtime async in WebAssembly, faster than desktop .NET on async workloads; debugging by C# line; calls that dispatch only to the types that reach them; large applications compile in less memory. |

[Full changelog](docs/changelog.md)

## Packages

<details>
<summary>Compiler, SDK, runtime and hosting packages</summary>

[NetWasm.Compiler.Browser](https://www.nuget.org/packages/NetWasm.Compiler.Browser) ·
[NetWasm.Compiler.Tasks](https://www.nuget.org/packages/NetWasm.Compiler.Tasks) ·
[NetWasm.Hosting](https://www.nuget.org/packages/NetWasm.Hosting) ·
[NetWasm.Hosting.Build](https://www.nuget.org/packages/NetWasm.Hosting.Build) ·
[NetWasm.Ref](https://www.nuget.org/packages/NetWasm.Ref) ·
[NetWasm.Runtime.Pack](https://www.nuget.org/packages/NetWasm.Runtime.Pack) ·
[NetWasm.Runtime.Wasm32](https://www.nuget.org/packages/NetWasm.Runtime.Wasm32) ·
[NetWasm.Runtime.Wasm64](https://www.nuget.org/packages/NetWasm.Runtime.Wasm64) ·
[NetWasm.Sdk](https://www.nuget.org/packages/NetWasm.Sdk) ·
[NetWasm.Templates](https://www.nuget.org/packages/NetWasm.Templates) ·
[NetWasm.Testing.VSTest](https://www.nuget.org/packages/NetWasm.Testing.VSTest) ·
[NetWasm.Toolchain](https://www.nuget.org/packages/NetWasm.Toolchain) ·
[NetWasm.Wit.Bindings.Tool](https://www.nuget.org/packages/NetWasm.Wit.Bindings.Tool)

[Ported-library packages](https://github.com/zion-sati/NetWasm.Libraries#packages) ·
[TUnit packages](https://github.com/zion-sati/TUnit-NetWasm#netwasm-packages)

</details>

## License

The compiler and the surrounding tools that create your deployable package,
with their tests, use the [NetWasm Community License
1.0](LICENSES/LicenseRef-NetWasm-Community-1.0.txt). Everything else is MIT,
subject to preserved upstream notices, including all code you need to deploy
an application: CoreLib, runtime libraries, the JavaScript host, templates and
generated support code. The Compact and NetWasmGC collectors are Apache-2.0.

The Community License is free for individuals, education, open-source projects,
evaluation, and small and medium-sized businesses: any organization with fewer
than 250 employees and less than USD 10,000,000 in annual revenue. Larger
organizations pay for internal commercial use by sponsoring a matching [GitHub
Sponsors tier](https://github.com/sponsors/zion-sati), from USD 149 a month for
five developers up to USD 2,499 a month for unlimited developers. OEM and
Commercial Offering use require a separate agreement. Generated applications
may use their authors' chosen licenses. The sponsorship itself is the license:
there is no license key, sign-in, activation, telemetry or technical
enforcement.

[Licensing guide](docs/licensing.md) ·
[Third-party notices](THIRD-PARTY-NOTICES.md) ·
Commercial licensing: <zion.sati@netwasm.com>

## Bring a workload

Start with `Console.WriteLine(42)`, then try the smallest real workload where
deployment size, sandboxing or portability matters. If something is missing,
open an [issue](https://github.com/zion-sati/NetWasm/issues). Concrete workloads
are how the 1.0 support boundary gets decided.
