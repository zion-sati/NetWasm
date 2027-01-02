# Generate C# bindings from WIT

NetWasm converts a selected WIT world into deterministic, reflection-free C#
source. The SDK generates it during the build from `NetWasmWit` items, and the
standalone `NetWasm.Wit.Bindings.Tool` produces the same source for other
workflows.

## Generate bindings during the build

Add a `NetWasmWit` item for each WIT input:

```xml
<ItemGroup>
  <NetWasmWit Include="wit/service.wit"
              World="docs:bindings@1.0.0/service"
              Namespace="MyApp.Host"
              Accessibility="Internal" />
</ItemGroup>
```

`Include` is a WIT file or a WIT package directory with its `deps`. In a
`WitWebWorker` project a package directory also sees NetWasm's platform
package, as the worker's own WIT does. `World` selects a world and may be
omitted when the input contains exactly one. `Namespace` replaces the namespace
the WIT package name gives, and `Accessibility` is `Public` (the default) or
`Internal`. Each item's bindings compile with the project and are generated
again when its WIT or the NetWasm version changes; two items need distinct file
or directory names.

The build runs the generator on the restored host tools, so it needs no Node.js
installation, in an application or a class library. With
`RestorePackagesWithLockFile`, also set `NetWasmRequiresHostTools` to `true` so
each development host keeps its own lock file (NWSDK089).

Bindings declare the managed side of a world. The component itself is still
built against the world that `NetWasmWitPath` and `NetWasmWorld` select; see
[Use the same world at runtime](#use-the-same-world-at-runtime).

## Run the standalone tool

Install the tool at the NetWasm version the project builds with, in a local
tool manifest, so the bindings match the SDK that compiles them:

```sh
dotnet new tool-manifest
dotnet tool install NetWasm.Wit.Bindings.Tool --version <version>
```

Run it as `dotnet tool run netwasm-wit-bindgen`, or `dotnet netwasm-wit-bindgen`
for short. When you upgrade NetWasm, update the tool to the same version and
regenerate. The second line of every generated file names the generator version
that produced it.

The package includes NetWasm's pinned platform-neutral `wasm-tools` module.
It requires Node.js 24 or newer on `PATH`, through `NETWASM_NODE_PATH`, or
through `EMSDK_NODE`. It does not require a native `wasm-tools` executable or
Emscripten.

For this `service.wit`:

```wit
package docs:bindings@1.0.0;

interface host {
  record point {
    x: s32,
    y: s32,
  }

  variant outcome {
    value(s32),
    message(string),
  }

  transform: func(input: point) -> outcome;
}

world service {
  import host;
  export evaluate: func(value: s32) -> s32;
}
```

run:

```sh
dotnet netwasm-wit-bindgen \
  --wit service.wit \
  --world docs:bindings@1.0.0/service \
  --output Bindings.g.cs \
  --accessibility internal
```

Omit `--world` when the input contains exactly one world. `--wit` accepts a
WIT file or package directory, or `-` to read the WIT from standard input. A
shell's process substitution works as well, as in
`--wit <(generate-wit)`. `--output -` writes the source to standard output.
`--accessibility` is optional and accepts `public` (the default) or
`internal`; it changes the accessibility of generated top-level declarations.
`--namespace` is optional and sets the namespace of the generated source. By
default the namespace comes from the WIT package name, as below.

The example above, directory input, omitted single-world selection, both
accessibility modes, and absolute input/output paths were executed against the
published tool. Its generated source contains
`HostImports.Transform(Point)` and this partial export declaration:

```csharp
namespace NetWasm.Wit.Docs.Bindings._1._0._0;

internal static partial class ServiceExports
{
    public static partial int Evaluate(int value);
}
```

Implement the partial method in application source:

```csharp
namespace NetWasm.Wit.Docs.Bindings._1._0._0;

internal static partial class ServiceExports
{
    public static partial int Evaluate(int value) => value * 2;
}
```

Regenerate `Bindings.g.cs` whenever the selected WIT world changes, or let the
build generate it from a `NetWasmWit` item instead.

## Run the generated bindings in a browser worker

To exercise both directions in the example above, create an application named
`BindingConsumer` with the template, put the initial contract in
`wit/service.wit`, and generate `Bindings.g.cs` before adding the worker
world:

```sh
dotnet new netwasm-app -n BindingConsumer
cd BindingConsumer
netwasm-wit-bindgen --wit wit/service.wit \
  --world docs:bindings@1.0.0/service \
  --output Bindings.g.cs --accessibility internal
```

Append this world to `wit/service.wit`:

```wit
world worker {
  include service;
  include netwasm:platform/platform@1.0.0;
}
```

The worker SDK materializes the platform dependency during the build. Use a WIT
package **directory** in `NetWasmWitPath`, separate from `obj` and `bin`.
For this example, replace the application project with:

```xml
<Project Sdk="NetWasm.Sdk">
  <PropertyGroup>
    <OutputType>WitWebWorker</OutputType>
    <TargetFramework>net10.0-netwasm</TargetFramework>
    <ImplicitUsings>disable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <NetWasmWitPath>$(MSBuildProjectDirectory)/wit</NetWasmWitPath>
    <NetWasmWorld>docs:bindings@1.0.0/worker</NetWasmWorld>
    <NetWasmApplicationWorld>docs:bindings@1.0.0/service</NetWasmApplicationWorld>
  </PropertyGroup>
  <ItemGroup>
    <NetWasmApplicationImport Include="host.mjs"
                              Module="docs:bindings/host@1.0.0"
                              ArtifactPath="host.mjs" />
    <Content Include="index.html;app.mjs"
             CopyToPublishDirectory="PreserveNewest" />
  </ItemGroup>
</Project>
```

Replace `Program.cs` with the implementation that calls the generated import:

```csharp
namespace NetWasm.Wit.Docs.Bindings._1._0._0;

internal static partial class ServiceExports
{
    public static partial int Evaluate(int value) =>
        HostImports.Transform(new Point(value, 0)).ValueValue;
}
```

Implement the WIT host import in `host.mjs`:

```js
export function transform(point) {
  return { tag: "value", val: point.x * 2 + point.y };
}
```

Add an `index.html` with `<output id="result">Starting...</output>` and
`<script type="module" src="./app.mjs"></script>`. In `app.mjs`:

```js
import { createWorker } from "./browser/BindingConsumer.worker-client.mjs";

const worker = await createWorker();
try {
  document.querySelector("#result").textContent =
    String(await worker.evaluate(21));
} finally {
  await worker.dispose();
}
```

Run `dotnet publish -c Release`, serve
`bin/Release/net10.0-netwasm/publish` over HTTP, and open `index.html`. It displays
`42`. This example exercises the generated record and variant marshalling,
JavaScript host import, managed export, and worker client using the released
packages.

After the worker world has been added, regenerate from the SDK's materialized
package, which contains the platform dependency. For the default Release wasm32
layout:

```sh
dotnet build -c Release
netwasm-wit-bindgen \
  --wit obj/Release/net10.0-netwasm/netwasm/wasm32/wit-worker-source \
  --world docs:bindings@1.0.0/service \
  --output Bindings.g.cs --accessibility internal
dotnet publish -c Release
```

The `obj` path is an intermediate build product. Keep authored WIT under
`wit` and regenerate after restoring/building with the selected SDK.

## Path and dependency rules

The packaged `wasm-tools` process is sandboxed. Its current working directory
is available as `.`, and absolute input paths are mapped explicitly. Run from
the WIT package/project directory or use absolute paths. A relative path that
escapes the working directory, such as `../contracts/service.wit`, is not a
portable invocation and can fail with an insufficient-capabilities error.

The tool does not download imported WIT packages. Keep every referenced package
in the input package's standard WIT dependency layout before generation.
Selecting a world that includes a missing package fails with `NW1009` and
names the unresolved package.

## Generated model

| WIT shape | Generated C# shape |
| --- | --- |
| `bool`, signed/unsigned integers, `f32`, `f64` | Corresponding C# scalar |
| `char` | `uint` Unicode scalar value |
| `string` | `string` |
| `list<T>` | `T[]` |
| `option<T>` | `WitOption<T>` |
| `tuple` | `ValueTuple` or C# tuple |
| `result<T, E>` | `WitResult<T, E>`; absent arms use `WitUnit` |
| record | Immutable generated struct |
| variant | Tag enum plus generated value struct |
| enum and flags | Generated enum; wide flags use the generated multiword representation |
| resource, `own`, and `borrow` | Generated resource handle classes with explicit ownership/disposal |
| an imported interface | Static wrapper methods of `<Interface>Imports`, that lower managed values to the canonical ABI, bound with `[WitImport("key", "function")]` |
| an exported interface's functions | Partial methods of `<World>Exports`, bound with `[WitExport("key", "function")]` |
| a world's own functions, types and resources | Members of `<World>Imports` and `<World>Exports`, bound with the one-argument `[WitImport("name")]` and `[WitExport("name")]` |
| exports | Partial managed methods plus generated canonical ABI entry points and post-return cleanup |

The generated marshalling is explicit C# and remains visible to closed-world
reachability. It does not require reflection or a runtime metadata registry.

The key in `[WitImport]` and `[WitExport]` is the name the world gives the
interface, which is also the name the component uses:
`namespace:package/interface@version` for an interface it names from a package
(without `@version` for an unversioned package), or its own name for an
interface it declares inline (`import api: interface { ... }`) or names itself
(`import calc: math;`). Classes take the same name: `ApiImports`, `CalcImports`.
Bindings from releases before this change used `namespace:package@version/interface`;
regenerate them.

Every generated name is unique. When two declarations would share one, for
example two interfaces called `types` from different packages, or two exported
interfaces with a `get` function, the colliding ones are qualified by their
resource, interface and package in turn (`WasiHttpTypesImports`, `RunGet`), and the others
keep their plain names.

The bindings, and the methods that implement a world's exports, can live in a
library the application references. The selected world binds each of its
exports to exactly one `[WitExport]` method, and its post-return cleanup to at
most one `[WitPostReturn]` method, in any assembly of the application. An
`async func` export binds to one assembly's `[ComponentExport]` methods in the
same way. The application's own methods come before a library's, and two
libraries that bind the same export are an error. When the application selects
no world, a library's WIT exports are unused.

A program with `Main` (`<OutputType>Exe</OutputType>`) is a command, and
exports only the `async func` exports its own project implements beside
`wasi:cli/run`. Set `OutputType` to `Component` to export a world, whether the
project or its libraries implement it.

An `async func` binds to a method returning `Task` or `Task<T>`: an import is
awaited, and an export is implemented by an async method. A component runs one
call of its async exports at a time; the Component Model's backpressure makes
the host hold further calls until the current one, including any stream or
future it is still writing, has finished. A received `stream<u8>` is a
readable `Stream` and a sent one is the `Stream` it copies; any other
`stream<T>` is an `IAsyncEnumerable<T>`; a `future<T>` is a `Task<T>` both
ways, while a future without a value binds to `Task`. A stream without an
element type, `map` types and a world placing one interface twice remain
unsupported by the binding generator. WIT feature gates use their defaults:
items behind `@unstable(feature = ...)` are excluded. WIT Web Worker application
exports additionally reject resource-bearing contracts and `async func` exports,
although the general binding generator supports both. These are explicit
generation failures, not silently reduced contracts.

### Cancel an import

Every `async func` import has a second overload that takes a `CancellationToken`
last:

```csharp
using var source = new CancellationTokenSource(TimeSpan.FromSeconds(5));
var weather = await WeatherImports.Forecast("Sydney", source.Token);
```

A token canceled before the call throws without starting it. Canceling during the
call asks the host to stop it, and the `await` throws an
`OperationCanceledException` with that token. The host may have finished by then,
and the call then returns its result. If the host stops the call before it has
taken the arguments, the call releases the resources, streams and futures you
passed. A program that never uses the overload is no larger for it.

A read of a received `stream<u8>` ends the same way when its token is canceled or
the `Stream` is disposed. Bytes that had already arrived are not lost: the read
returns them. A read started while another one waits is served after it, in the
order they started. Nothing ends a pending read of another `stream<T>`, an
`IAsyncEnumerable<T>`, until the writer sends or closes.

A synchronous `Read` blocks the program until it has its bytes. Meanwhile
`CancelAfter` cancels nothing unless the program has made a synchronous call
before, such as `HttpClient.Send`. A `Read` in code that runs while another
`Read` waits, such as the continuation of an earlier `ReadAsync` or a token's
callback, can throw `NotSupportedException`; use `ReadAsync` there.

## Use the same world at runtime

Generation defines managed declarations; it does not select the application's
runtime boundary. The project must compile and package against the matching WIT
world. For a browser worker, set `NetWasmWitPath`, `NetWasmWorld`, and the
application-only `NetWasmApplicationWorld` as described in
[C# Web Workers](web-workers.md#wit-workers).

Do not mix up the three interop planes:

- WIT imports/exports are language-neutral Component Model contracts.
- `[JSImport]`/`[JSExport]` use NetWasm's direct JavaScript ABI.
- `[LibraryImport]` and `[UnmanagedCallersOnly]` link a static C ABI inside
  the final application.

Choose the narrowest boundary that matches the host and data model.
