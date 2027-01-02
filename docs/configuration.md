# Configuration reference

Every NetWasm setting is an MSBuild property or item. Set a property in the
project file:

```xml
<PropertyGroup>
  <NetWasmOptimization>O3</NetWasmOptimization>
</PropertyGroup>
```

or for one build on the command line, as `dotnet publish -c Release
-p:NetWasmOptimization=O3`. The defaults below are what the SDK uses when the
project leaves a property unset. A property that depends on the configuration
says so; anything not listed behaves as in any other .NET project.

## What the project builds

| Setting | Default | Values and meaning |
| --- | --- | --- |
| `TargetFramework` | set by the template | `net10.0-netwasm`, or `net11.0-netwasm` with the .NET 11 SDK; [when to choose which](project-kinds.md#net100-netwasm-or-net110-netwasm). `TargetFrameworks` takes both. The older `netwasm0.1` still builds, with warning `NWSDK105`, and is removed in a later release. |
| `OutputType` | `Exe` | `Exe` builds a program with `Main`; `JsModule` builds C# exports that JavaScript calls; `WitWebWorker` builds a worker described by WIT; `Component` builds a component that exports a WIT world (such as an HTTP service); `CoreModule` builds a plain core module for an engine without the Component Model. See [what a project can build](project-kinds.md). |
| `NetWasmTarget` | `wasm32` | `wasm32` or `wasm64`, the address width. See [targets and output formats](targets-and-outputs.md). |
| `NetWasmRawWasm` | `false`; `true` for a `JsModule` | `true` builds a raw core module run by NetWasm's JavaScript host instead of a component. An `Exe` needs it only when its code imports application JavaScript modules with `[JSImport]`. |
| `NetWasmJavaScriptHosts` | `page` for a `JsModule` | Where a `JsModule` runs: `page`, `worker`, `node` or `custom` (your own code loads it), as a semicolon-separated list, each at most once. See [JavaScript interop](javascript-interop.md#choose-a-host). |
| `NetWasmWorld` | `command` for an `Exe` | The WIT world a `Component` or `CoreModule` exports, such as `service` for an HTTP service. |
| `NetWasmWitPath` | the toolchain's own package | The WIT package that holds `NetWasmWorld`, as an absolute path. |
| `NetWasmHttpServiceNamespace` | `$(RootNamespace)` | The namespace of the generated HTTP service entry point. See [HTTP services](http-services.md). |
| `NetWasmBarebones` | `false` | Experimental. `true` compiles C# without a core library or garbage collector, as a `CoreModule`, a `Component` or a `Library`. See [barebones C#](barebones.md). |
| `NetWasmBarebonesSystemLibrary` | the SDK's own | The System library a barebones project compiles against: a path, or `None` when the project or one it references declares the System types. |
| `NetWasmOverwriteFreedMemory` | `true` in Debug, `false` otherwise | In a barebones project, `free` fills the memory it frees with the byte `0xDD`, so that using a deleted object shows. See [the allocator](barebones.md#the-allocator). |
| `NetWasmPublishTarget` | `portable` | `portable` publishes for Node and other WASI hosts; `browser` publishes a page deployment with a generated `run()` module. |
| `NetWasmMaximumMemorySizeBytes` | `4294901760` (65,535 pages) for `wasm32`, `17179869184` (16 GiB) for `wasm64` | The most linear memory the program can grow to, in bytes: a multiple of 65,536 no larger than the default. A `wasm32` memory stops one 64 KiB page short of 4 GiB. Set it lower to bound what a deployment may use. |
| `NetWasmInitialHeapSizeBytes` | `65536` | The heap the program starts with, after the runtime's static data, rounded up to whole 64 KiB pages; memory grows from there as the program allocates. |

## Optimization

| Setting | Default | Values and meaning |
| --- | --- | --- |
| `NetWasmOptimization` | `O0` in Debug, `Oz` otherwise | `None`, `O0`, `O1`, `O2`, `O3`, `Os` or `Oz`. `O1` to `O3` favor speed, `Os` and `Oz` size; within each group only what `wasm-opt` runs differs. Each group is a set of the switches in the [optimization reference](optimization.md), which a project can also set one by one. |
| `NetWasmOptimizerConverge` | `false` | `true` repeats Binaryen's passes until the module stops shrinking: a slower build for a slightly smaller module. |
| `NetWasmOptimizerLowMemoryUnused` | `false` | `true` lets Binaryen assume the first KiB of memory is unused, which NetWasm guarantees, and fold constant address offsets into loads and stores. |
| `NetWasmOptimizerMergeSimilarFunctions` | `true` at `Os` and `Oz`, `false` otherwise | Functions that differ only in constants and the functions they call, such as a generic method's code for many types, share one body when that saves enough. `false` keeps every copy at `Os` and `Oz`; `true` merges them at `O1` to `O3` too. It has no effect at `None` and `O0`, in a build with `NetWasmDebugInfo`, or in one that compiles for a browser through `NetWasm.Compiler.Browser`. See [similar functions](optimization.md#similar-functions). |
| `NetWasmRelaxedSimd` | `false` | `true` lets the operations .NET leaves to the hardware, such as `Vector128.MultiplyAddEstimate` and `Vector128.ShuffleNative`, use WebAssembly's relaxed SIMD instructions. Their results may then differ between engines, and the module runs only on an engine with relaxed SIMD. See [relaxed SIMD](optimization.md#relaxed-simd). |
| `NetWasmHotReload` | `true` for a page's Debug build under `dotnet watch`, `false` otherwise | Whether an edit replaces code in the running page and keeps its state; see [hot reload](sdk-quickstart.md#hot-reload). `true` asks any Debug build for it, for [your own development server](hot-reload-servers.md); other configurations ignore it. |
| `NetWasmFastEdits` | `auto` | Whether saving a C# file under `dotnet watch` updates the page without a `dotnet build`; see [hot reload](sdk-quickstart.md#hot-reload). `auto` builds for each edit if one of the project's own targets uses the C# files. `true` does not look at the targets. `false` always builds. |
| `NetWasmLoadedCompiler` | `true` | Whether the compiler stays loaded between the edits of a hot-reload build under `dotnet watch`, which makes them faster and takes memory; see [hot reload](sdk-quickstart.md#hot-reload). `false` starts no such process and makes no copy of the compiler. |
| `NetWasmSiteMap` | Set by the SDK; read it only | The JSON file that names every file of a page project's site and the address it is served at; see [your own development server](hot-reload-servers.md#serve-the-site). |
| `NetWasmManagedInliningHints` | `Auto` | How `[MethodImpl(MethodImplOptions.AggressiveInlining)]` is treated: `Auto` follows the level, `Preserve` always honors it, `IgnoreAggressive` never does. |
| `NetWasmManaged*` | `Auto` | One switch per compiler optimization; see the [optimization reference](optimization.md). |
| `NetWasmStartupSnapshot` | `Auto` | `Auto` starts each instance from the runtime's setup, done while building, at `O1` to `O3`, except in very small programs; `Enabled` does in every program, also at `Os` and `Oz`; `Disabled` never. See [startup snapshot](optimization.md#startup-snapshot). |
| `NetWasmRuntimeGlobalBaseAlignment` | `65536` at `O0`, unset otherwise | Where the runtime's static data starts: the application's data end rounded up to this many bytes, a power of two of at most 16 MiB; `0` turns it off. At `O0` an edit that adds a string or a static keeps the runtime linked by the last build, for at most 64 KiB of unused memory, usually one more initial page. Where that page would pass `NetWasmMaximumMemorySizeBytes`, the runtime starts where it would without it. |
| `NetWasmGarbageCollector` | unset, which is `Compact` | `Compact`, `NetWasm`, `NetWasmGen` or `Bump`. See [choosing a garbage collector](runtime-garbage-collection.md). |
| `NetWasmBuildTimeRegex` | `true` | Regex patterns written as constants become compiled code at `O1` and above. `false` leaves them to the interpreter. See [regular expressions](optimization.md#regular-expressions). |
| `NetWasmCompiledUnits` | `true` at `O0` and `None`, `false` otherwise | `true` keeps each method's compiled code under `obj/` and recompiles only the methods an edit affects. |
| `NetWasmVerifyCompiledUnits` | `false` | `true` also compiles every reused method and fails the build if it differs. |
| `NetWasmMaxCpuCount` | unset, which is every core | The most cores the compiler and `wasm-opt` each run on, a whole number of at least 1. Fewer cores keep the machine free for other work and need less memory; the output is the same. `BINARYEN_CORES` in the environment still sets `wasm-opt`'s own number. A compiler kept loaded under `dotnet watch` keeps the number it started with. MSBuild's `-maxcpucount` sets how many projects build at once, each with its own compiler. |
| `NetWasmRuntimeSharedCacheDirectory` | unset, which is your user's local application data | The folder that holds the linked runtimes all of your projects share, in `NetWasm/runtime-cache` below it; at most 128 MB. A relative path starts at the project. `none` shares no runtime. An environment variable of the same name sets it for every build, such as on a build server. See [how it works](how-it-works.md). |
| `NetWasmCompileTimings` | `false` | `true` makes the compiler write one line with the time each of its stages took (metadata, early cutoff, analysis, layouts, emission, ...). `NETWASM_COMPILE_TIMINGS=1` in the environment does the same for every compile a build runs. |
| `NetWasmCodeSplitting` | `false` | `true` cuts the code that only `LazyModule.LoadAsync` bodies reach into pieces the JavaScript host fetches on first use. Needs `NetWasmRawWasm` (a `JsModule`, or a raw-module command); otherwise the build stops with `NW1024`. Turns off compiled units. See [code splitting](code-splitting.md). |

## Diagnostics

| Setting | Default | Values and meaning |
| --- | --- | --- |
| `NetWasmTypeNames` | `Full` | Type names come from a sidecar file that a program loads only if it reads a name. `ExceptionTypeNamesOnly` keeps only the exception types' names, for crash reports, and `None` writes no file: names read `type#<id>`, and looking a type up by name throws. |
| `NetWasmManagedStackTrace` | `true` in Debug, `false` otherwise | Managed stack traces with method names, and source lines where the build has them. |
| `NetWasmStructuredDiagnostics` | `true` in Debug, `false` otherwise | Rich failure reports from the host: the exception's type, message and stack trace as structured data. See [diagnostics](diagnostics.md#managed-exceptions-and-diagnostic-profiles). |
| `NetWasmMissingApiAsError` | `false` | A call to a member NetWasm lacks compiles to code that throws `MissingMethodException` or `MissingFieldException`, with warning `NW1016`. `true` makes `NW1016` an error. |
| `NetWasmJavaScriptInteropAsError` | `false` | JavaScript interop that a WASI component reaches, which has no JavaScript host, compiles to code that throws `PlatformNotSupportedException`, with warning `NW1023`. `true` makes `NW1023` an error. |
| `NetWasmMinifyJavaScript` | `true` in Release, `false` otherwise | Whether the generated JavaScript is minified. |

## Host capabilities

A NetWasm program reaches files, the network, clocks and random numbers only
through what its host grants. These settings are the grants `dotnet run`,
`dotnet test` and a browser deployment's generated `run()` use. A host you
write passes its own.

| Setting | Default | Values and meaning |
| --- | --- | --- |
| `NetWasmGrantWorkingDirectory` | `true` | Mounts the working directory, read-write, at its own path. |
| `NetWasmGrantTemporaryDirectory` | `true` | Mounts a private temporary directory at `/tmp`, deleted after the run. |
| `NetWasmPreopen` item | none | Mounts another directory: `Include` is the host directory, `GuestPath` its absolute path inside the program, and `Access` is `readOnly` or `readWrite`. See [host capabilities](host-capabilities.md#files). |
| `NetWasmNetworkPolicy` | `allowAll` | `allowAll` or `denyAll`, for sockets, DNS and `HttpClient`. |
| `NetWasmTlsSupport` | `true` | TLS through `wasi:tls`, which `SslStream`, `HttpClient` over HTTPS and `ClientWebSocket` need. A host without `wasi:tls` needs `false`; `SslStream` then throws `PlatformNotSupportedException`. |
| `NetWasmRandomness` | `true` | Grants the host's random number source. |
| `NetWasmClockGrant` item | `wall;monotonic` | The clocks granted: `wall`, `monotonic` or both. |
| `NetWasmEnvironmentVariable` item | none | An environment variable: `Include` is its name, `Value` its value. |
| `NetWasmArgument` item | none | A command-line argument passed to `Main`, in item order. |

```xml
<ItemGroup>
  <NetWasmEnvironmentVariable Include="TZ" Value="Australia/Melbourne" />
  <NetWasmArgument Include="--verbose" />
</ItemGroup>
```

## Time zones

| Setting | Default | Values and meaning |
| --- | --- | --- |
| `NetWasmTimeZone` item | none | A zone the deployment ships, such as `Australia/Melbourne`. Without zones, local time is UTC. |
| `NetWasmTimeZoneMode` | `Selected` when zones are listed | `Selected` ships the listed zones; `Full` ships every zone and takes no `NetWasmTimeZone` items. |

The program's zone is the `TZ` environment variable, which NetWasm never takes
from the host. See [time zone assets](timezone-assets.md).

## JavaScript, workers and WIT

| Setting | Default | Values and meaning |
| --- | --- | --- |
| `NetWasmJavaScriptModule` item | none | A JavaScript file that implements a `[JSImport]` module: `Include` is the file, `Module` the module name the C# code imports. See [choose the output kind](sdk-quickstart.md#choose-the-output-kind). |
| `NetWasmSiteFile` item | none | A file a browser deployment serves, declared during the build. See [run a browser project](sdk-quickstart.md#run-a-browser-project). |
| `NetWasmWit` item | none | A WIT file or package to generate C# bindings from: `World` selects the world, `Namespace` the C# namespace, and `Accessibility` is `Public` or `Internal`. See [WIT-to-C# bindings](wit-bindings.md). |
| `NetWasmWorkerClientClass`, `NetWasmWorkerClientNamespace` | from the worker project, in `$(RootNamespace).Workers` | Metadata on a worker `ProjectReference` that names its generated client. See [C# Web Workers](web-workers.md). |

## Feature switches

.NET's feature switches, such as `InvariantGlobalization`,
`UseSystemResourceKeys` and `EventSourceSupport`, work as in any .NET project,
and the code a switch turns off leaves the program. NetWasm's defaults differ
from desktop .NET's in a few places; see
[feature switches](sdk-quickstart.md#feature-switches).

## Toolchain

`dotnet restore` selects the compiler, Node, `wasm-ld`, `wasm-opt` and
`wasm-tools` from one host-tools package; nothing else needs installing.

| Setting | Default | Values and meaning |
| --- | --- | --- |
| `NetWasmCompilerPath` | the restored `nwc` | Another `nwc` executable, such as one built from source. |
| `NETWASM_NODE_PATH`, `NETWASM_WASM_LD_PATH`, `NETWASM_WASM_OPT_PATH`, `NETWASM_WASM_TOOLS_PATH` | the restored tools | Environment variables naming another executable by absolute path. An invalid one fails the build rather than falling back. |
