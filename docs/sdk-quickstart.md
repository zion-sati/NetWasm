# NetWasm SDK quickstart

Before porting an application, review the
[WASI-backed .NET surface](support-status.md#wasi-backed-net-surface). Files,
directories, sockets, DNS and `HttpClient` work over WASI 0.3, within what the
host grants; there is no subprocess API and no managed threading or thread-pool
runtime.

## 1. Install .NET

Install [.NET SDK 10.0.303 or newer](https://dotnet.microsoft.com/download/dotnet/10.0).
NetWasm's own repository builds with the .NET 11 SDK. SDK 10.0.302
and earlier carry a [CoreCLR ARM64 thread-static publication race](https://github.com/dotnet/runtime/issues/127776)
that can terminate parallel compilation with `SIGSEGV`; Microsoft shipped the
[fix](https://github.com/dotnet/runtime/pull/127843) in runtime 10.0.11.

Linux distributions package only the 10.0.1xx SDK (for example `pacman -S
dotnet-sdk` on Arch, `dnf install dotnet-sdk-10.0` on Fedora and RHEL), which
NetWasm does not support. On those distributions,
install Microsoft's SDK with the
[install script](https://learn.microsoft.com/dotnet/core/install/linux-scripted-manual)
instead. A NetWasm project built with an older SDK stops with `NWSDK086`.

Visual Studio loads a .NET SDK only when it is recent enough for it: SDK
10.0.3xx and 10.0.4xx need Visual Studio 2026 (18.0) or newer, and SDK 11.0.1xx needs
18.11 or newer ([Microsoft's table](https://learn.microsoft.com/dotnet/core/porting/versioning-sdk-msbuild-vs#targeting-and-support-rules)).
Visual Studio 2022 is not supported: it loads none of the SDKs NetWasm accepts.

The supported development hosts are Linux x64/ARM64, macOS ARM64 and Windows
x64/ARM64. On Windows ARM64, use the native ARM64 .NET SDK; the x64 SDK under
emulation cannot select the ARM64 host-tools package.
The pinned Linux tools need glibc 2.28 or newer; the Linux package carries
Node's `libatomic.so.1` dependency. Musl-based distributions such as Alpine
are not supported development hosts and stop with `NWSDK041`. The pinned
macOS Node binary needs macOS 13.5 or newer.

Projects from the templates build with whichever .NET SDK `dotnet` selects:
the newest one installed, unless a `global.json` you add chooses another.
NetWasm accepts SDK 10.0.303 or newer, including .NET 11; to compile C# 15
source, use the .NET 11 SDK version recorded in
[`eng/csharp15-toolchain.json`](../eng/csharp15-toolchain.json). An isolated
.NET 11 SDK installation is sufficient; NetWasm does not also require the
.NET 10 SDK. The templates target `net10.0-netwasm`, which builds with either
SDK. With the .NET 11 SDK a project can target `net11.0-netwasm`, or both: the
same code compiles to the same module, with C# 15 and packages' `net11.0`
builds. See [which to choose](project-kinds.md#net100-netwasm-or-net110-netwasm).

`net10.0-netwasm` is .NET's own target framework on the `netwasm` platform, as
`net10.0-browser` is for Blazor, so NuGet takes a package's `net10.0`, `net9.0`,
`net8.0` or .NET Standard build, newest first; `net11.0-netwasm` adds the
`net11.0` build. The project still compiles
against NetWasm's framework, NetWasm.App, not Microsoft.NETCore.App. The
platform version, 1.0, changes only when NetWasm's platform contract breaks.
Older projects target `netwasm0.1`; it still builds, with warning
`NWSDK105`, and is removed in a later release. A `net10.0-netwasm` project
cannot use a package that ships only `netwasm0.1` assets, because NuGet cannot
read that framework back from its assets file; such a package needs a
`net10.0-netwasm` or `net8.0` and later build.

SDK selection does not change NetWasm's `float`/`double` to `decimal`
rounding rule. Even with the .NET 10 SDK and C# 14 or earlier, NetWasm selects
the [newer exact-binary-input conversion](corelib-runtime.md#binary-floating-point-to-decimal-policy),
not desktop .NET 10's seven/fifteen-significant-digit rule. The linked
compatibility note describes the qualified source-branch behavior; check the
release containing this change before relying on it in a published SDK.

For an ordinary application or test project, no separate Emscripten, Node.js,
LLVM/LLD, Binaryen, Git or Python installation is needed. `dotnet restore`
selects one host-tools NuGet package for the machine doing the build. That
package supplies `nwc`, the NetWasm compiler, as a native executable, and the
pinned Node, `wasm-ld`, `wasm-opt` and `wasm-tools` tools. The first restore
downloads the package (about 90 MB compressed on macOS ARM64, plus the other
NetWasm dependencies); NuGet caches it for subsequent
projects. Package sizes differ by host. Builds do not download tools.

After a successful restore, `dotnet build --no-restore`, `dotnet run
--no-build --no-restore` and `dotnet test --no-build --no-restore` can use the
cached packages offline. `dotnet clean` leaves the shared NuGet cache intact.
Wasmtime remains optional and is not needed for the standard SDK build, run or
publish journey.

## 2. Install the templates

```bash
dotnet new install NetWasm.Templates
```

## 3. Create and run an application

```bash
mkdir HelloNetWasm
cd HelloNetWasm
dotnet new netwasm-app
dotnet restore
dotnet build
dotnet run
```

The template prints `42`. Debug builds include managed stack traces by default.
Release omits their instrumentation and method-symbols sidecar unless
`NetWasmManagedStackTrace=true`. `NetWasmTypeNames` is `Full` in every
configuration: a program that reads a type name loads the names from its
type-symbols sidecar, and a program that reads none pays nothing for them.
`ExceptionTypeNamesOnly` keeps only the exception types' names, for crash
reports, and `None` leaves the file out; names then read `type#<id>` and
looking a type up by name, as `Type.GetType(string)` does, throws (see
[type names](support-status.md#type-names)).
Structured rich failure reporting also defaults on in Debug and off in Release,
with the independent `NetWasmStructuredDiagnostics` switch. See
[exception profiles and their non-desktop boundaries](diagnostics.md#managed-exceptions-and-diagnostic-profiles).

Debug builds compile at `O0` and keep each method's compiled code under `obj/`, so
the next build compiles only the methods an edit affects. A kept method is reused
only while everything its code was built from still holds. When an edit changes only
method bodies and each edited method still uses what it used before, the build patches
the last module with those methods instead of compiling the program again. Set
`NetWasmCompiledUnits=false` to compile every method each time,
`NetWasmCompiledUnits=true` to keep compiled code at other levels too, or
`NetWasmVerifyCompiledUnits=true` to also compile every reused method and fail the
build if it differs.

Release builds optimize at `Oz` unless `NetWasmOptimization` names another level.
Binaryen's `wasm-opt` runs the level's passes once over the linked module. Set
`NetWasmOptimizerConverge=true` to repeat them until the module stops shrinking:
on DoomSharp that took the optimizer about twice as long for a module 0.04% (`Oz`)
to 0.12% (`O3`) smaller, and rendered no faster. A later round can also remove
calls to `NoInlining` methods that an earlier round found empty, which makes some
micro-benchmarks up to three times faster. The published benchmarks build with
it, as a CI release build can afford to.

At `Os` and `Oz`, functions that differ only in constants and the functions they
call, such as the copies of a generic method that a serializer makes for each type
it handles, share one body. `NetWasmOptimizerMergeSimilarFunctions=false` turns it
off, and `true` turns it on at `O1` to `O3`. See
[similar functions](optimization.md#similar-functions) for what it saves and costs.

NetWasm places nothing in the first KiB of memory, so it can let Binaryen assume
that memory is unused, as Emscripten's optimized builds do. Binaryen then folds a
constant added to an address into the load or store that uses it. It is off by
default, as it measured no faster overall; set
`NetWasmOptimizerLowMemoryUnused=true` to turn it on.

An application or runnable test project restores one host-tools package. A
plain or dual-target library does not; its consumer selects the host package.
If you move a restored checkout to another development host, run `dotnet
restore` again. An ambient `node`, `wasm-ld` or Binaryen installation does not
replace the restored defaults. For an intentional override, set
`NETWASM_NODE_PATH`, `NETWASM_WASM_LD_PATH`,
`NETWASM_WASM_OPT_PATH` or `NETWASM_WASM_TOOLS_PATH` to the corresponding
executable's absolute path. A `wasm-tools` override must be the toolchain's own
release.
Invalid overrides fail validation rather than falling back silently.

If you enable NuGet lock files with `RestorePackagesWithLockFile=true`, the SDK
uses a host-qualified name such as `packages.linux-x64.lock.json` for an app or
test project. Commit the files for the development hosts you support. A
checkout with an older `packages.lock.json` can run an unlocked restore to
generate the new host file, then review and remove the old file. To keep a
deliberate custom name, set `NuGetLockFilePath` explicitly; one explicit lock
file shared across different hosts must be regenerated for each host.

### Choose the output kind

[What a project can build](project-kinds.md) introduces each kind with its
template; this section covers raw output and its JavaScript modules in depth.

An application's `Main` can be synchronous or asynchronous (`Task Main`,
`Task<int> Main`) without any setting: the host waits for the returned task
and uses its exit code. What a project builds is chosen by `OutputType` and,
for application-owned JavaScript imports, `NetWasmRawWasm`:

| What you are building | Project setting | Output |
| --- | --- | --- |
| A program with `Main` | `OutputType=Exe` (the default) | A WASI 0.3 command component |
| A program with application-owned `[JSImport]` modules | `OutputType=Exe` plus `NetWasmRawWasm=true` | Raw, with the NetWasm JavaScript host |
| C# exports that JavaScript calls, with no `Main` | `OutputType=JsModule` and `NetWasmJavaScriptHosts` | Raw, with a generated `open()` module |
| A worker described by WIT | `OutputType=WitWebWorker` | A component with generated WIT bindings |
| A component that exports a WIT world, such as an HTTP service | `OutputType=Component` and `NetWasmWorld` | One WASI 0.3 component, `<AssemblyName>.wasm` |
| A module for an engine without the Component Model | `OutputType=CoreModule` and `NetWasmWorld` | One plain core module with no WASI |

Async code alone is not a reason to set `NetWasmRawWasm=true`. For example, an
entry point that directly imports an application JavaScript module selects
raw output because of that import:

```xml
<PropertyGroup>
  <NetWasmRawWasm>true</NetWasmRawWasm>
</PropertyGroup>
```

```csharp
using System.Runtime.InteropServices.JavaScript;

internal static class Host
{
    [JSImport("report", "app.host")]
    internal static extern void Report(int value);
}
```

Without it the program still builds, as a WASI command component, which has
no JavaScript host: calling `Host.Report` throws
`PlatformNotSupportedException`, as .NET's `[JSImport]` does outside a
browser.

The raw host must receive JavaScript functions for the exact module name
(`app.host` above). Selecting raw output supplies the compatible ABI; it does
not invent or globally discover that JavaScript module. For a browser page,
declare the module file in the application project:

```xml
<ItemGroup>
  <NetWasmJavaScriptModule Include="page-host.mjs" Module="app.host" />
</ItemGroup>
```

The same item supplies modules to `JsModule` projects and to ordinary raw
browser applications. The SDK bundles the module into the generated browser
bootstrap. Plain names
such as `app.host` work here; this route does not require a versioned application
provider or a copied bootstrap. When the bootstrap runs on the page, the module
runs in that page's realm and can access its DOM:

```js
// page-host.mjs
export function report(value) {
  document.querySelector("#result").textContent = String(value);
}
```

Publish with `NetWasmPublishTarget=browser`, serve the publish directory from
any static web server, and call the generated `run()` from
`./browser/<AssemblyName>.mjs` in the page's module script. During development,
`dotnet run -p:NetWasmPublishTarget=browser` does both; see
[Run a browser project](#run-a-browser-project). It starts the
published deployment with the project's arguments, environment and grants; see
[JavaScript interop](javascript-interop.md) for its options.

A program that is not published for a browser gets the same modules when
`dotnet run`, `dotnet test` or `node netwasm.host.mjs` runs it in Node.js. The
host imports each module the program uses as the program starts. A module that
needs a page, such as one that reads `document` as it loads, fails the run, and
the error names the module.

This is an authored module binding; the host does not read a global module
registry. Custom hosts can instead use their declared application-provider
contracts. WASI-backed APIs supplied by NetWasm, including `HttpClient`, sockets
and files, do not become application-owned `[JSImport]` modules and do not
require raw output for this reason.

Configuration failures identify the mismatched boundary:

- `NW1009` means reached imports are outside the selected WIT world.
- `NW1010` rejects a requested component boundary that cannot represent the
  reached application-owned JavaScript imports.

JavaScript module and worker projects select their boundary with `OutputType`.
Use `dotnet new netwasm-app --host page`, `--host worker` or `--worker wit` for
those workflows. The [C# Web Workers guide](web-workers.md) covers both
boundaries, generated clients, notifications, failure handling, and worker
lifecycle.

An asynchronous `Main` remains alive until its task completes. A JavaScript
event can invoke a delegate registered through `[JSImport]` and complete that
task. When C# should keep answering JavaScript for the life of the page,
publish a `JsModule` and call its exports instead of keeping `Main` waiting. A
service returning `JSSubscription` must return an object
with a `dispose()` method, such as `{ dispose() { /* remove the listener */ } }`.
Release the subscription in a managed `finally` block.

Command execution returns an execution outcome, not a live export table; a
`JsModule` provides live exports on the page or in a worker. The
`--host worker` template generates a `*.worker-client.mjs` module:
`await createWorker({ onNotification })` waits for readiness and returns named
Promise-based export methods. Worker code uses notifications to request DOM
updates on the page. `dispose()` drains accepted calls before closing;
`terminate()` stops the worker and rejects pending calls. Calls after either
closure are rejected. This worker boundary does not expose exports from a
page's already-running `Main`.

When a `Task` or `ValueTask` export faults, its rejected promise preserves the
managed message in `error.message`. The worker error's `managed` property also
contains `typeId`, `typeName`, `message` and `stackTrace`. Debug traces include
available source files and line numbers. Optional diagnostic metadata can be
unavailable, in which case `typeName` is null and the numeric type ID remains.

### Write an HTTP service

`dotnet new netwasm-serverless` creates an HTTP service: a component whose
`ServiceExports.Handle` takes an `HttpRequestMessage` and returns an
`HttpResponseMessage`. `dotnet run` does not serve it; publish it and run it in
any `wasi:http` 0.3 host, such as `wasmtime serve`, Spin or wasmCloud.
[HTTP services](http-services.md) covers the project, the handler and each host.

### Host capabilities

A program reaches only the directories, network and other capabilities its host
grants. `dotnet run` and `dotnet test` mount the working directory and a private
`/tmp`; mount more with `NetWasmPreopen` items, or with `--dir` for a published
program. [Host capabilities](host-capabilities.md) shows what each host grants
and how to grant more.

### Feature switches

A project sets .NET's feature switches as it would for any .NET application:
with properties such as `<UseSystemResourceKeys>`, `<InvariantGlobalization>` or
`<HttpActivityPropagationSupport>`, or with a `RuntimeHostConfigurationOption`
item. `AppContext` reads them as .NET reads `runtimeconfig.json`. A switch
marked `Trim="true"`, as every one the SDK sets from a property is, is also
folded when the program compiles: the code it turns off leaves the program, as
trimming removes it, and so do the code paths that an assembly's embedded
`ILLink.Substitutions.xml` stubs for it, the framework's included (while
`EventSourceSupport` is false, `EventSource.IsEnabled()` is false and event
logging leaves the program).

NetWasm's defaults include no more than Blazor WebAssembly's:
`UseSystemResourceKeys` is true (libraries report resource keys; set it to
false for their full messages), `Http3Support` and `EnableUnsafeUTF7Encoding`
are false, and `DebuggerSupport` is false outside Debug builds.
`UseSizeOptimizedLinq` is false, where Blazor WebAssembly sets it to true, so
LINQ uses the iterators desktop .NET uses by default. Diagnostics are off, as in .NET's own WebAssembly runtime:
`MetricsSupport`, `HttpActivityPropagationSupport` and `EventSourceSupport` are
false, and a project that wants HttpClient's distributed tracing or metrics sets
the first two to true.

### Run a browser project

`dotnet run` runs what `dotnet publish` produces. An application published for
the local launcher, the default, runs in Node. A browser project, a `JsModule`
or `WitWebWorker` project or an application published with
`NetWasmPublishTarget=browser`, is served on `http://localhost:5080/`, or
another free port when 5080 is in use, until you stop it:

```text
$ dotnet run
Now listening on: http://localhost:5080/
```

Open the address to load the page the project publishes, its `index.html`. The
server serves each file the project publishes from where the build left it, at
the path `dotnet publish` copies it to, so it serves the published site without
publishing it. A project that publishes no `index.html`, such as a worker
module whose page is in another project, stops with `NWSDK052`; run the
project with the page instead. Choose the port with `dotnet run -- --port
8080`. The server is for development: it listens on the loopback interface
only and serves each file as it is on disk, without caching. A library cannot
be run (`NWSDK018`).

Under `dotnet watch`, the server stays up for the whole session. Each rebuild
after a save updates the site it serves.

#### Hot reload

Hot reload is a preview feature. In a Debug build under `dotnet watch`, an edit
of C# replaces the changed code in the pages that are open. Their state stays: static fields, objects, what the
user typed. An edit may change method bodies and add methods, overrides, lambdas,
classes, enums, fields and properties, or be the first to use a library.

Five things differ from an app that starts with the edited code:

- A field added to a class has its default value in the objects that already
  exist, and `MemberwiseClone` does not copy it.
- An added static field with an initial value has that value, also in a class that
  is in use already, where .NET's own hot reload shows the default. In a class
  whose static constructor has run it has its default value, as in .NET. Only
  what the initial value calls itself counts as code of the app: a lambda that a
  library runs at once, or a `ToString` that it calls, runs without a restart.
  So does a library's method that changes an object the app has, as in
  `static bool added = Names.Add("x");`.
- A delegate made before its lambda was changed to capture another variable, or
  taken away, goes on running the lambda's old code.
- An added `GetHashCode` applies to objects that are in a dictionary or a set
  already, which keeps the hash codes it has. It may no longer find them, as
  after an edit of the body of `GetHashCode`.
- An `async` method or iterator that waits while you edit it may run its old
  code to its end.

Most edits take a moment. For some, NetWasm compiles the whole application again,
which takes longer in a large one. The page still keeps its state, and the
terminal says why:

```text
NetWasm: Compiling the whole application for this edit: the edit of App.Page.Show needs something that the running app was built without.
```

Some edits start the app again, and the terminal says why:

```text
NetWasm: Hot reload starts the app again: App changed a type or member it had, an attribute, a reference, a resource or its first module initializer.
```

These are a base type or interface added to or removed from a type, a virtual
method added to or removed from a struct or an interface, a finalizer, a field
added to a struct, a field taken away or given another type, the first static
constructor you write for a class, the first initial value of a static field in
a class if it calls code of the app, changes an object or array the app has, or
the field was there before, a changed constant, a class, or an iterator or
anonymous type in use, taken away, an `await` or `yield` that is removed, moved
or added before another one, another form of `Main`, a first module initializer,
a `JSHost.ImportAsync` of a module the app did not name when it started, and the
first use of files, sockets, standard input, local time or another type of
multi-dimensional array.
A change of the project file, the page's own JavaScript or its other files
reloads the page. So does every edit in a project with a
[custom host](configuration.md).

In a very large application, of a hundred thousand methods or more, an edit
takes much longer than in a small one. An edit that adds an interface, an enum
or a delegate type, adds a class with an attribute that the app looks up as it
runs, boxes a struct it adds, as an interpolated string does, or is the first to
use a generic type such as `List<T>` with another type argument, takes longer
too. It keeps the state, but the app is compiled whole for it.

`dotnet watch` itself can miss a save made while it builds, as it can for any
.NET app. If the page does not show your last edit, save the file again.
After you delete `obj` or move the project's folder, start `dotnet watch` again.

A type named by `[assembly: MetadataUpdateHandler(typeof(...))]` is told of
each edit, as in .NET, so that a UI library can draw again.

Only code in the solution's own projects is replaced. A build with code
splitting, or with `NetWasmOptimization` other than `O0`, reloads the page
instead. Hot reload works in pages and their module workers, but not in Node or
in components, which `dotnet watch` starts again. A hot-reload build asks the
host for the console, the clocks and random numbers, and for files to read its
type names from, even if the program does not use them yet. If your page has its own WASI host that lacks one, the
browser console names it. If the project denies the clocks or random numbers,
each edit reloads the page. To build as without `dotnet watch`, set
`NetWasmHotReload` to `false`.

To answer an edit sooner, `dotnet watch` leaves the `.wasm` file in `bin` as it
was and writes the edits beside it, in `*.load.wasm`. The page starts with both.
When something else requests the `.wasm` file, such as a script of your own, the
development server has it built whole and then answers. That takes longer, and the
terminal names the file. The next `dotnet build`, `dotnet run` or `dotnet publish`
makes it whole too. `dotnet publish --no-build` and `dotnet pack --no-build` cannot,
so right after an edit they fail with NWSDK146: run `dotnet build` first, or leave
out `--no-build`.

Saving a C# file of the app updates the page without a `dotnet build`, and so does
adding, renaming or deleting one:
while `dotnet watch` runs, the C# compiler stays loaded and compiles the edit
with your project's own generators and analyzers. Everything else is still a
build: XAML, project files, packages, resources,
projects that your app references, and every edit that NetWasm cannot show to
give what a build gives. The first save after `dotnet watch` starts is a build
too. An error of the compiler or of an analyzer leaves the page as it is and
appears in the terminal, as in a build.

None of your project's build targets runs for such an edit. A target that runs
after the build, such as one that copies files, runs again with the next build. If
a target of yours uses the C# files before NetWasm compiles the app, or runs a
program there, each edit is a build, and the terminal names the target. So is it
with a package whose target uses the C# files or the compiled assembly there, as
one that rewrites the assembly does:

```text
NetWasm: Each edit of a C# file is a build. The target ListPages in /work/App/App.csproj uses C# files. If the page does not depend on it, set NetWasmFastEdits to true.
```

Each edit is also a build on Windows, in a project with `EnableDefaultItems` set
to `false`, where `NetWasmLoadedCompiler` is `false`, and once something other than
NetWasm's own host has requested the edited `.wasm` file. The loaded C# compiler
takes about 0.3 GB of memory for a small project and 1 to 1.5 GB for a very large
one. To build for each edit, set
`NetWasmFastEdits` to `false`.

While `dotnet watch` runs, NetWasm's own compiler stays loaded between your edits
as well, so that the next one takes less time. Between edits it holds about 200 MB for a small
page project and 1.8 GB or more for a very large one, which takes about 3 GB while it compiles.
It gives that back 15 minutes after the last edit, when memory runs short, or
when `dotnet watch` ends; the next edit starts another. When it ended for a reason
of its own, the next build or edit says which. It starts only on a machine with
7 GB of memory or more, and only if what the project needs is free. On Windows it runs from a copy in
`%LOCALAPPDATA%\NetWasm\nwc`, about 60 MB for each NetWasm version; a new
version removes the old copies. On Windows, a build that runs with other
administrator rights than the loaded compiler compiles by itself. An error that keeps it from starting is told in
one line, and the edit is compiled as before. To build without it, set
`NetWasmLoadedCompiler` to `false`.

A Release build never contains hot reload. A Debug build outside `dotnet watch`
has it when you ask with `NetWasmHotReload=true`, for a
[development server of your own](hot-reload-servers.md).

The site is every file the project publishes: its content items, NetWasm's own
files and its workers' files. A target that copies files into the publish
directory after `Publish` adds them to the published site only, not to the
served one. Declare such files during the build instead, as `NetWasmSiteFile`
items with the `SitePath` they are served at, relative to the publish
directory, in a target listed in `NetWasmCollectSiteFilesDependsOn`:

```xml
<PropertyGroup>
  <NetWasmCollectSiteFilesDependsOn>$(NetWasmCollectSiteFilesDependsOn);AddShellFiles</NetWasmCollectSiteFilesDependsOn>
</PropertyGroup>

<Target Name="AddShellFiles">
  <ItemGroup>
    <_ShellFile Include="shell/**/*" />
    <NetWasmSiteFile Include="@(_ShellFile->'%(FullPath)')"
                     SitePath="%(_ShellFile.RecursiveDir)%(_ShellFile.Filename)%(_ShellFile.Extension)" />
  </ItemGroup>
</Target>
```

Name the metadata through another item, as `_ShellFile` does here: inside a
target, a bare `%(RecursiveDir)` would apply each `NetWasmSiteFile` declared
before it. `dotnet publish` copies each declared file to its `SitePath`. A file
with `Fallback="true"` is served and published only where no other file has its
path.
## 4. Publish

Publish a portable local deployment:

```bash
dotnet publish -c Release -o publish/local
```

The local publish contains the selected `netwasm.host.mjs` launcher and its
portable deployment closure. Copy the folder anywhere and run it with your own
Node.js, as `dotnet run` does:

```bash
node publish/local/netwasm.host.mjs first second
```

The launcher passes the arguments to `Main`, inherits the environment, grants
the network, clocks and random numbers, and exits with the program's exit code.
A published run mounts no directories unless you name them with
`--dir HOST[::GUEST]`, as Wasmtime's `--dir` does, before the program's
arguments (`--` ends the launcher's options). A directory without a guest path
is seen at its own absolute path, and the program starts in the shell's
working directory:

```bash
node publish/local/netwasm.host.mjs --dir . --dir ./data::/data first second
```
 A program that uses `HttpClient` carries the
Node.js HTTP client it needs under `node_modules`, so nothing else is
installed. A command component also runs in any WASI 0.3 host, such as
[Wasmtime](https://wasmtime.dev/):

```bash
wasmtime run --dir . publish/local/HelloNetWasm.wasm first second
```

Add `-Shttp -Sinherit-network` for a program that uses `HttpClient`, and
`-Sinherit-network -Sallow-ip-name-lookup -Stls` for one that uses sockets
with TLS: `SslStream`, `SocketsHttpHandler`, `ClientWebSocket`, `SmtpClient` or
`WebRequest`, which can reach TLS and so import `wasi:tls` even when a run uses
none. Wasmtime's `wasi:tls` trusts only its bundled public roots. For a host
without `wasi:tls`, set `<NetWasmTlsSupport>false</NetWasmTlsSupport>`: the
program then imports no `wasi:tls`, and `SslStream` throws
`PlatformNotSupportedException`.

Publish the browser-selected deployment instead:

```bash
dotnet publish -c Release -p:NetWasmPublishTarget=browser -o publish
```

The SDK writes the selected browser deployment to `publish/browser`, alongside
the portable `publish/local` deployment above. Release publishing selects and
minifies only the JavaScript host closure needed by that deployment. It does
not bundle unused local/component or browser/raw strategies into one universal
file. Set `-p:NetWasmMinifyJavaScript=false` only when readable JavaScript is
useful for diagnosis.

## 5. Create a dual-target library

```bash
cd ..
mkdir HelloNetWasm.Library
cd HelloNetWasm.Library
dotnet new netwasm-lib
dotnet restore
dotnet build
dotnet pack -c Release
```

The library targets `net10.0-netwasm` and `net10.0`. The consuming application
selects its host and capabilities.

## 6. Generate C# bindings from WIT when needed

A `NetWasmWit` item generates C# bindings for a WIT world during the build,
with the project's own NetWasm; the [WIT bindings guide](wit-bindings.md)
describes it. The same generator is also a standalone .NET tool:

```bash
dotnet new tool-manifest
dotnet tool install NetWasm.Wit.Bindings.Tool --version <version>
dotnet netwasm-wit-bindgen --wit service.wit --world example:service@1.0.0/service --output Bindings.g.cs
```

Install the tool at the NetWasm version the project builds with; the local
tool manifest keeps the two together.

Omit `--world` when the WIT document contains exactly one world. The tool
carries the pinned platform-neutral wasm-tools module and does not require a
native `wasm-tools` installation. This standalone command is separate from the
SDK build: it still needs Node.js 24+ available on `PATH`, through
`NETWASM_NODE_PATH` or through `EMSDK_NODE`.

Use `--accessibility internal` for application-private generated types (the
default is `public`). The [WIT bindings guide](wit-bindings.md) covers a
complete example, dependency layout, generated types, and regeneration.
See also the [JavaScript interop guide](javascript-interop.md) and the
[two-way static C interop tutorial](static-native-interop.md).

## 7. Upgrade NetWasm

A project names the NetWasm SDK version it builds with on the first line of its
project file:

```xml
<Project Sdk="NetWasm.Sdk/<version>">
```

To upgrade, change that version to the release you want, then restore and
build:

```bash
dotnet restore
dotnet build
```

The SDK version selects the matching runtime, toolchain and host-tools
packages, so a project references none of them itself. Libraries and test
projects upgrade the same way.

Update the templates, so that new projects start on the latest release:

```bash
dotnet new install NetWasm.Templates
```

If you generate WIT bindings with the standalone tool, update it to the same
version and regenerate; bindings from `NetWasmWit` items regenerate with the
build:

```bash
dotnet tool update NetWasm.Wit.Bindings.Tool --version <version>
```

To keep every project in a repository on one version, leave the version off
each `Sdk` attribute (`<Project Sdk="NetWasm.Sdk">`) and set it once in the
repository's `global.json`:

```json
{
  "msbuild-sdks": {
    "NetWasm.Sdk": "<version>"
  }
}
```

A version on the `Sdk` attribute takes precedence over `global.json`, which
applies only to projects that leave it off. Projects created by earlier
templates use this form; change the version in `global.json` to upgrade them.
