# CLI, build, and deployment entry points

For application development, see the [SDK quickstart](sdk-quickstart.md).
This page covers source builds and the compiler, `nwc`, built from source at
`src/NetWasm.Compiler.Cli/bin/<Configuration>/net10.0/nwc.dll`.

## Build

Versions are pinned in `global.json` and `eng/toolchain.json`:

```sh
dotnet restore NetWasm.slnx
npm ci
eng/verify-toolchain.sh
dotnet build NetWasm.slnx -c Release --no-restore
```

Install and activate Emscripten 6.0.7; it supplies the supported Node.js 24+
and `wasm-ld`/LLD 24+ tools. The native runtime source build also needs CMake,
Ninja, Git, Python 3 and the repository's pinned validation tools. Set
`NETWASM_EMSDK_ROOT` only for repository workflows that intentionally select an
Emscripten root outside the activated shell.

## The compiler, nwc

`nwc` compiles one managed assembly to a core WebAssembly module. Its command
line follows `csc`: an option starts with `-` (or `/`), takes its value after a
colon, a switch ends in `+` or `-`, and `@file` reads more options from a
response file.

```sh
nwc -out:application.wasm -r:NetWasm.CoreLib.dll -runtimelayout:layout.json App.dll
```

`-target:exe`, the default, compiles an executable from the assembly's entry
point, `-target:library` a library, and `-target:function` a module entered
through the static method `-entry:Namespace.Type::Method` names.
`-export:name=Namespace.Type::Method` exports more static methods. `-r:<assembly>`
references the closed reference closure; repeat it or separate files with `,`
or `;`. `-platform:wasm32|wasm64` defaults to wasm32 and
`-optimize:None|O0|O1|O2|O3|Os|Oz` to Oz.

The sidecars are written only when an option names them: `-interopmanifest`,
`-runtimelayout`, `-compilermetadata`, `-typesymbols` and `-methodsymbols`. Native callbacks need `-runtimelayout`; their object file
is the output's name with `.callbacks.o` unless `-callbackobject:<file>` names
it. `-wit` and `-world` select the WIT package and world, and `-source` names a
source file for stack traces. `[JSImport]`/`[JSExport]` declarations describe
the generated raw JavaScript boundary; WIT declarations require a selected
world.

`nwc` prints its banner unless `-nologo`, reports a failure as
`error NW1234: message`, the form MSBuild reads as a build error, and exits
with code 1. `nwc -help` lists every option.

The SDK passes a project's feature switches to `nwc`. Run directly, `nwc` takes
them as `-featureswitch:<name>=<true|false>`. Without
`System.Resources.UseSystemResourceKeys`, the framework's messages are full text;
SDK builds set it to true, for resource keys.

`-diagnosticlog:<path>` enables the structured compiler `ILogger` stream
and writes JSON Lines to that file. `-diagnosticloglevel:<level>` sets the
least severe entries it keeps: `Trace`, `Debug` (the default), `Information`,
`Warning`, `Error` or `Critical`. `-diagnostictrace:<path>` enables the
full compiler support trace and automatically writes the same log to
`<path>.passes/compiler.log.jsonl` unless an explicit diagnostic-log path is
also supplied. Both facilities are disabled by default. See
[compiler diagnostics](diagnostics.md#compiler-support-bundles) before
sharing these artifacts.

`-methodsymbols:<path>` is opt-in managed stack-trace instrumentation: it
writes the names of captured managed frames to that file. `nwc` writes no
DWARF itself: the SDK adds it when it links a Debug build (see
[debug information](support-status.md#debug-information-dwarf)). See the
[support status](support-status.md#managed-stack-traces) for the frames.
`-typesymbols:<path>` writes the exception types' names, which hosts read for
crash reports. `-typenames:Full` also names there every type whose name the
program can read, and makes the program read them; `-typenames:ExceptionTypeNamesOnly`, the default, keeps the
exception types; and `-typenames:None` writes no names, so it takes no
`-typesymbols` (see
[type names](support-status.md#type-names)). A program opens these files from
`/netwasm-sidecars/` under its assembly's name with `.wasm`: one compiled from
`App.dll` opens `App.wasm.type-symbols` and `App.wasm.method-symbols`, so name
the files to match. See [program sidecars](diagnostics.md#program-sidecars).
A JavaScript host that NetWasm writes gives a raw module these files with one
call, which takes less code: the SDK passes `-hostgivessymbols+` for it. A host of
your own needs nothing new: without the option, the module opens its files.

`-gc:<collector>` names the collector the program will run with: `Compact`,
`NetWasm`, `NetWasmGen` or `Bump`, as `NetWasmGarbageCollector` spells them,
which the SDK passes. A program compiled for `NetWasmGen` records its stores
of references, and its runtime must be the `NetWasmGen` one; for any other
collector, or without the option, the program is the same. See
[choosing a garbage collector](runtime-garbage-collection.md).

The separate `NetWasm.Wit.Bindings.Tool` package writes reflection-free C#
bindings; the compiler CLI does not generate C# source, and a `NetWasmWit` item
runs the same generator during an SDK build. Install the tool at the project's
NetWasm version, in a local tool manifest, and invoke it:

```sh
dotnet new tool-manifest
dotnet tool install NetWasm.Wit.Bindings.Tool --version <version>
dotnet netwasm-wit-bindgen --wit service.wit --world service --output Bindings.g.cs
```

Omit `--world` when the document contains exactly one world. `--wit` also
accepts a WIT package directory, or `-` to read standard input, and `--output -`
writes to standard output. `--namespace` sets the generated namespace and
`--accessibility public|internal` the generated types' accessibility. The tool carries
the pinned platform-neutral wasm-tools module; no native `wasm-tools`
installation is required. Unlike an SDK application build, this standalone
command needs Node.js 24+ on `PATH`, through `NETWASM_NODE_PATH` or through
`EMSDK_NODE`.

The optional `--accessibility public|internal` selects generated top-level
accessibility (default: public). See [WIT-to-C# bindings](wit-bindings.md) for a
complete contract, type mappings, dependencies, and regeneration.

`nwc componentize` accepts required `-coremodule`, `-wit`, `-out`, and
`-manifest`, plus optional `-runtimemodule`, `-world`, `-platform`,
`-interopmanifest`, `-jcoversion`, and `-preview3shimversion`. Component
output is wasm32 + WASI 0.3; wasm64 fails with `NW1010` rather than
downgrading. The SDK validates generated products with its packaged,
integrity-checked wasm-tools module.

## Runtime and hosts

Build the matching runtime from the compiler’s layout:

```sh
eng/build-netwasm-runtime.sh \
  --runtime-layout build/netwasm/runtime-layout.json \
  --target wasm32 --configuration release \
  --output build/netwasm/runtime.wasm
```

The runtime exports `collect_when_idle` and `collect_when_quiet`. A host that
embeds the linked core module itself calls the first when it is idle between
calls into the module and the second once it has stayed quiet; NetWasm's
JavaScript hosts and a component's own event loop already do. See
[collection policy](runtime-garbage-collection.md#collection-policy).

A raw module built with `NetWasmRawWasm`, which a `JsModule` sets, is run by
NetWasm's JavaScript hosts, so of the runtime's functions it exports only the
ones they call: `collect_when_idle`, `collect_when_quiet`, `handle_release`,
`native_alloc`, `native_free`, `exception_get_active`,
`exception_get_active_type_id` and `exception_clear_active`. Another host of
such a module can't call the rest. A plain core module exports them all.

Raw core output runs through the generated JavaScript adapter in Node or a
browser served over HTTP, with explicit `consumerModules`. Components run in
a host implementing declared WIT/WASI imports (for example Wasmtime) or can
be transpiled for a browser with the pinned `jco`. The end-to-end scripts are
host/validation references, not an application SDK.
