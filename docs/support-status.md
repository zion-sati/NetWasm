# Support status and roadmap

NetWasm is a pre-1.0, closed-world .NET-to-WebAssembly toolchain. This page is
the canonical public status inventory: it separates implemented contracts from
work that is only partly qualified, planned, blocked by tools, or deliberately
outside the platform profile. It does not promise a release date or imply that
an unlisted desktop API is available.

Read this with the [targets and output formats](targets-and-outputs.md),
[CoreLib/runtime compatibility](corelib-runtime.md), and [compiler
diagnostics](diagnostics.md) references. A library is compatible only when its
reachable CIL, API dependencies, target, and host capabilities fit all of those
contracts.

## How to read the statuses

| Status | Meaning |
| --- | --- |
| Complete / supported | Implemented within the stated NetWasm profile and covered by the retained target/host acceptance appropriate to that contract. This status is a feature-support statement, not a desktop-API or 1.x ABI stability guarantee. |
| Conditional | Implemented only when the selected target and host provide the documented capability or deployment input. The capability is never implicit; absence fails clearly or leaves the API outside the selected application profile. |
| Partially qualified | The implementation and focused evidence exist, but a required public qualification cell, final-link step, or distribution hand-off remains incomplete. Do not treat it as a published framework package. |
| In progress | Some groundwork or implementation exists, but NetWasm makes no public support claim for the feature. |
| Deferred | Deliberately designed or postponed work; no current feature flag or API support follows from its design. |
| External toolchain blocker | NetWasm cannot complete the requested target because required third-party Component Model tooling is not available end to end. |
| Intentionally unsupported | Outside the closed-world, single-reactor profile by design, rather than merely unfinished. |

## Complete / supported

### Core language, runtime, and selected library profile

The supported profile includes C# 15 in stable language mode when the project
selects the .NET 11 SDK and targets `net11.0-netwasm` or sets `LangVersion`.
Projects using earlier language versions remain supported with the .NET 10 SDK.
NetWasm consumes the resulting CIL, so this does not add runtime reflection, `dynamic`, runtime assembly loading, or other
features outside the profile described below.

The supported profile includes direct CIL-to-Wasm compilation, closed-world
reachability and concrete generic specialization, exact GC, exceptions,
finalization, value types, arrays, delegates, generic interface/virtual
dispatch, strings, invariant formatting, scalar numerics including `decimal`,
the bounded interpreter-only [expression-tree execution
profile](expression-trees.md), and the selected collection, stream, date/time,
task, cancellation, JavaScript interop, WIT, and WASI contracts described in
[CoreLib/runtime compatibility](corelib-runtime.md).

Selected adjacent-library work is also implemented within that same profile,
including synchronous and asynchronous LINQ, selected immutable/frozen and
ordered collections, regular expressions, and reflection-free,
source-generated `System.Text.Json`. These are selected contracts, not a claim
that every member in the corresponding desktop namespace is present. There is
not yet a generated member-by-member compatibility catalog.

### Target and host boundary

The target width and host contract are separate choices. “Supported” below
means the named output boundary; it does not give a component capability to a
raw core module or make browser APIs implicit.

Supported development hosts are macOS ARM64, Linux ARM64/x64 and Windows
ARM64/x64. The SDK restores one native tool package for the development host;
Windows ARM64 requires the native ARM64 .NET SDK. An x64 .NET SDK running under
Windows ARM64 emulation cannot select the ARM64 tool package.
The pinned macOS Node binary requires macOS 13.5 or newer. Linux host tools
require glibc 2.28 or newer; the restored Linux package includes Node's
`libatomic.so.1` dependency.

| Output boundary | wasm32 | wasm64 / Memory64 |
| --- | --- | --- |
| Core module | Supported | Supported |
| Raw core module with generated JavaScript adapter | Conditional: the host supplies the explicit JavaScript contract | Conditional: the host must implement Memory64; addresses cross the adapter as checked `BigInt` values |
| WASI 0.3 Component | Conditional: the host must implement the Component Model with its async ABI and WASI 0.3, and provide every import the component declares | Not available; see [external toolchain blocker](#external-toolchain-blocker) |

Chromium is the primary browser acceptance target. Firefox is retained for
compatibility coverage. WebKit is exercised for wasm32; it is not a wasm64
Memory64 execution target. A wasm64 raw-core deployment therefore requires a
Memory64-capable host. A Component host, such as Wasmtime 50 (`wasmtime run
-Wcomponent-model-async -Sp3`, or `wasmtime serve -Sp3 -Scli` for an HTTP
service) or NetWasm's Node.js and browser hosts, must implement the imports
declared by the selected world. NetWasm never uses WASI Preview 1; an engine
without the Component Model can load a plain core module (`<OutputType>CoreModule</OutputType>`),
which has no WASI, so its system APIs throw `PlatformNotSupportedException`
unless the host provides those services through the module's world. Besides its
world, such a module imports one function of NetWasm's when the program uses
randomized hashing (string hash codes, `HashCode`, and the dictionaries and
records built on them) or creates an unseeded `Random`: `get-random-u64` from
`cm32p2|netwasm:runtime/random@1` (`cm64p2|` on wasm64). It takes nothing and
returns an `i64` of fresh random bits on every call; they seed randomized
hashing against hash flooding, so the host should take them from a secure
source.

| Project | Output | Runs in |
| --- | --- | --- |
| Command (`<OutputType>Exe</OutputType>`, `Main`) | Component, `wasi:cli/command` | Wasmtime, wasmCloud, Node.js (the published folder), `dotnet run` |
| Component (`<OutputType>Component</OutputType>`) | Component exporting the world `NetWasmWorld` selects | Other components, Wasmtime, Spin, wasmCloud, jco |
| HTTP service (a Component whose world is `service`) | Component, `wasi:http/service` | `wasmtime serve`, Spin, wasmCloud |
| WIT worker (`<OutputType>WitWebWorker</OutputType>`) | Component with the application's world | Browser workers |
| JavaScript module (`<OutputType>JsModule</OutputType>`) | Raw core module and NetWasm's JavaScript host | Browser pages and workers, Node.js |
| Plain core module (`<OutputType>CoreModule</OutputType>`) | Self-contained core module importing only its world (and NetWasm's random bits when it uses randomized hashing), no WASI | Any engine with the required features |

## Conditional capabilities and deployment inputs

The selected `Random` and deterministic `Guid` APIs are complete/supported.
`Guid` creation, parsing, formatting, equality, hashing, and byte conversion
need no host service. `Guid.NewGuid()` is Conditional: it requires the declared
WASI random capability. There is no weak pseudo-random or JavaScript fallback
when that capability is absent.

UTC `System.TimeZoneInfo` behavior is complete/supported. Local
`System.TimeZoneInfo` and timezone-asset behavior are Conditional: the host
must provide a deployment-selected, versioned asset through standard WASI
environment (`TZ`) and filesystem capabilities. As on desktop .NET, local time is
UTC when `TZ` names no zone the deployment can read, never the host's zone, and
lookups report a missing zone as not found and unreadable data as invalid; there
is no custom timezone WIT import. See [timezone assets](timezone-assets.md).

The retained date/time profile provides Gregorian arithmetic, invariant
formatting and parsing, ordinary non-leap file-time conversion, selected
IANA-zone conversion, custom zones, and `TimeZoneInfo` string serialization.
Named cultures, alternate calendars, and automatic IANA/Windows identifier
mapping are outside the profile. Local `DateTime`
binary serialization is rejected because its desktop payload embeds machine
timezone assumptions. `TimeZoneInfo.ClearCachedData()` clears facade object
caches but deliberately preserves the immutable TZ/asset snapshot selected at
startup; changing `TZ` during one component lifetime is unsupported.

Component capabilities are Conditional too. A component receives only the
WIT/WASI imports declared by its selected world, and its host must supply each
one before managed code begins. Clocks, streams, randomness, filesystem access,
and timezone assets are never implicitly available.

### Code splitting

[Code splitting](code-splitting.md) (`NetWasmCodeSplitting`) is Conditional. It
needs NetWasm's JavaScript host, which fetches each piece on first use. A
`JsModule` page, a worker `JsModule` and a browser command are qualified end to
end in Chromium, Firefox and WebKit, and the Node.js raw-module command and
`JsModule` under Node.js. WASI commands, Components, WIT workers and plain core
modules link one module, and the build rejects splitting for them (`NW1024`).
Pieces are cut from the one closed-world program at build time; runtime assembly
loading stays [intentionally unsupported](#intentionally-unsupported).

### WASI-backed .NET surface

The checked-in WASI 0.3.2 WIT closure describes upstream interfaces, and the
Hosting provider catalog describes interfaces that a host adapter can supply.
Neither is a claim that NetWasm exposes every corresponding .NET API. The
closed-world compiler retains only imports reached by the application, so a
component imports only what its program uses. Every system service goes through
the program's platform (`NetWasmPlatform`; `WasiPlatform` by default in a
component), which an application can replace with its own.

| Area | Available | Not available |
| --- | --- | --- |
| Files and directories | `System.IO.File`, `FileStream`, `Directory`, `DirectoryInfo`, `FileInfo`, `Path` and their readers and writers over WASI 0.3's filesystem, within the directories the host grants (`dotnet run` grants the working directory and a private temporary directory; a published command takes `--dir` in the Node.js launcher or Wasmtime). A browser page or worker mounts files with NetWasm's mount API. | Permissions, ownership, locking, watching, and paths outside the granted directories. |
| Networking | `System.Net.Sockets` (`Socket`, `TcpClient`, `TcpListener`, `UdpClient`, `NetworkStream`) and `Dns` over WASI 0.3's sockets, blocking (with `ReceiveTimeout` and `SendTimeout`, and `TcpClient`'s and `NetworkStream`'s timeouts, which end a send or receive with `SocketError.TimedOut` and leave the socket usable, as on Unix) and asynchronous, wherever the host supplies them (NetWasm's Node.js launcher, as `dotnet run` uses, and Wasmtime do; a browser has none); WebSockets (`ClientWebSocket`, `WebSocket.CreateFromStream`), `wss://` included; TLS clients through `SslStream` over the host's `wasi:tls` (NetWasm's Node.js launcher, and Wasmtime with `-S tls`), which `SocketsHttpHandler` (HTTP/1.1, HTTP/2, proxies, authentication), `wss://` and `SmtpClient`'s `EnableSsl` use (for a host without `wasi:tls`, `NetWasmTlsSupport` set to false leaves the import out); `HttpClient` over `wasi:http`, blocking (`HttpClient.Send`, `HttpWebRequest.GetResponse`, `WebClient`'s synchronous methods) and asynchronous, and HTTP services that answer it; server-sent events (`System.Net.ServerSentEvents`: `SseParser` over any stream, such as an `HttpClient` response's, and `SseFormatter`). | Non-blocking connect, accept and datagrams (a non-blocking stream socket sends and receives what is ready, as on Linux), `Poll`/`Select` (and so `TcpListener.Pending`), Unix domain sockets, multicast and broadcast, binding a dual-mode socket to the IPv6 wildcard, reverse DNS, WebSocket compression, HTTP/3 (no QUIC), and what `wasi:tls` lacks: TLS server mode, client certificates, checking whether a certificate has been revoked, allowing TLS 1.3 only (each of these throws `PlatformNotSupportedException`), ALPN (HTTP/2 over TLS falls back to HTTP/1.1), reporting the negotiated protocol or the server's certificate, and accepting a certificate the host rejects. A program that can reach TLS imports `wasi:tls`, so it needs a host that has it. |
| CLI and processes | Command-line arguments, environment variables, standard input, output and error, the exit code (`Environment.ExitCode` or `Main`'s result), `Environment.Exit` and `Environment.FailFast`. | `System.Diagnostics.Process`, child-process creation, shell execution, process enumeration and ambient machine/user/process discovery. |
| Concurrency | Single-reactor `Task`, `ValueTask`, cancellation, timers and readiness-driven continuations; synchronous I/O APIs over WASI's asynchronous operations inside a command or an async export; TPL Dataflow (`System.Threading.Tasks.Dataflow`), whose blocks run their delegates on the reactor one at a time, so `MaxDegreeOfParallelism` above 1 interleaves asynchronous delegates at their awaits without running two at once. | Managed threads, workers sharing the managed heap, a managed thread pool, `Task.Run` parallelism, blocking waits on a task (including a synchronous `DataflowBlock.Receive` that has to wait for an item, which throws `PlatformNotSupportedException`), and shared-memory/atomic threading semantics. Source-compatibility shims do not provide concurrency. |
| Host and browser services | Explicit application WIT imports and explicit JavaScript imports in the applicable output mode. | Implicit DOM, fetch, storage, registry, proxy, certificate-store or other ambient OS/browser services. |

The timer entry in this profile means `TimeProvider`, `ITimer`,
`PeriodicTimer`, `System.Threading.Timer`, cancellation deadlines and
framework-owned delay/wait timers. `TaskFactory` (`Task.Factory`,
`StartNew`, `ContinueWhenAll`/`ContinueWhenAny` and `FromAsync`) runs its work
on the reactor like the direct `Task` APIs; `TaskCreationOptions.LongRunning`
does not start a thread.

This table describes the public managed compatibility boundary. It does not
forbid Hosting from using a capability internally, nor does it turn every
interface in a selected WIT world into a .NET API.

### Managed stack traces

Rich exception diagnostics are a build-profile choice, not a promise of desktop
.NET diagnostic behavior. See [the exception-profile defaults, opt-ins and
interop payload boundaries](diagnostics.md#managed-exceptions-and-diagnostic-profiles).

SDK Debug builds enable managed stack instrumentation by default and write the
frame names to `<program>.wasm.method-symbols` beside the program; Release
builds leave both out unless `NetWasmManagedStackTrace=true`. `nwc` enables the
same behavior with `-methodsymbols:<path>`. The program reads that file at
startup (see [program sidecars](diagnostics.md#program-sidecars)), and
`Exception.StackTrace` then names each captured frame. A frame without a name
reads `method#<id>`. `System.Diagnostics.StackTrace` and `StackFrame` read the same
frames: `new StackTrace(exception)` reports the frames `Exception.StackTrace`
reports, `new StackTrace()` and `new StackFrame()` capture the current thread's
frames from the constructor's caller, and each frame carries the method's display
name and, when requested and available, its document and line. IL and native
offsets are unknown, and `StackFrame.GetMethod()` is unavailable because it needs
reflection. Without the instrumentation, those constructors throw
`PlatformNotSupportedException`. Debug builds also give debuggers these
frames' C# lines; see [debug information](#debug-information-dwarf).

### Type names

A program carries no type names itself. `NetWasmTypeNames=Full`, the default in
every configuration, writes the names a program can read to
`<program>.wasm.type-symbols` beside it when it reads any, and the program loads
them at startup (see
[program sidecars](diagnostics.md#program-sidecars)). It can read those of the
types it makes objects of or names in `typeof`, and of the types their facts lead
to, such as base types; all of them if it looks types up by a name or lists an
assembly's types. A program that never reads
a name carries neither the names nor the code that loads them. At O1 to O3, Os
and Oz, nor does one that only reads or prints names of types known when it is
built, such as `typeof(Order).Name`, `order.GetType()` of a sealed class or
`$"no {typeof(T)}"`: those names are plain strings in the module. Names form as
.NET forms them: `typeof(List<int>).FullName` is
``System.Collections.Generic.List`1[[System.Int32, NetWasm.CoreLib, Version=…, Culture=neutral, PublicKeyToken=null]]``,
its `ToString()` is ``System.Collections.Generic.List`1[System.Int32]``, and
`Assembly.FullName` and `GetName()` read the assembly's display name. CoreLib's
assembly is `NetWasm.CoreLib`, where .NET's is `System.Private.CoreLib`. An
assembly's name does not depend on `NetWasmTypeNames`: a program that reads one
carries its assemblies' names in its own module.

Built with `NetWasmTypeNames` set to `ExceptionTypeNamesOnly` or `None`, or run
where its host mounts no sidecars, a program has no type names. `Type.Name`, `Type.FullName` and `Type.ToString()`
return `type#<id>`, the type's runtime type ID in decimal (`type#37`), whether
the `Type` came from `typeof` or `GetType()`. `Type.Namespace` returns `null`,
and `Type.AssemblyQualifiedName` returns `type#37, ` and the assembly's name.
The default `Object.ToString()` returns the same text, and `Exception.ToString()`
and framework messages that name a type use it. Each type has its own text, the
same however code reaches the type, so a dictionary keyed by type name keeps
working.

Looking a type up by name needs those names. With them,
`Type.GetType(string)`, `Assembly.GetType(string)` and `Module.GetType(string)`
find the program's type whose `FullName` or `AssemblyQualifiedName` is the whole
string (`Type.GetType("Sample.Order")`), and `GetNestedType(string)` and
`GetInterface(string)` match by name. Names are matched as written, not parsed,
and a type nothing in the program uses is not found: the lookup returns `null`,
or throws `TypeLoadException` with `throwOnError`. Without type names these
lookups throw `PlatformNotSupportedException`.

### Runtime type information

Every type a program can reach answers, at run time and without the sidecar,
what .NET 11 answers for its kind (`IsValueType`, `IsEnum`, `IsInterface`,
`IsClass`, `IsAbstract`, `IsSealed`, `IsArray`, `IsSZArray`, `IsByRef`,
`IsPointer`, `IsGenericType`, `IsGenericTypeDefinition`,
`ContainsGenericParameters`, `IsGenericParameter`, `IsTypeDefinition`,
`IsByRefLike`), `Type.GetTypeCode`, `GetArrayRank()`, `BaseType`,
`IsAssignableFrom` and `IsAssignableTo`. `Attributes` and the queries built on
it (`IsPublic`, `IsNotPublic`, the `IsNested*` visibilities, `IsVisible`,
`IsSerializable`, `IsAutoLayout`, `IsLayoutSequential`, `IsExplicitLayout`,
`IsAnsiClass`, `IsImport`, `IsSpecialName`) read the type's metadata as .NET
reports it. `IsFunctionPointer` holds for a function pointer type, such as an
array of them has for its element, and `IsUnmanagedFunctionPointer` for one
with an unmanaged calling convention; their signatures are not readable. As on .NET, a
type's `Type` object is also its `TypeInfo`: `GetTypeInfo()` returns the type
itself, and `TypeInfo`'s members answer as the `Type` members they forward to.

A type's relations come from the same table. `GetGenericArguments()` and
`GenericTypeArguments` return its generic arguments (an open definition's
parameters), `GetGenericTypeDefinition()` its open definition, and
`GetElementType()` an array's, pointer's or by-reference type's element.
`DeclaringType`, `ReflectedType` and `IsNested` return its enclosing type: a
nested type of a generic type reports the open definition, a generic type
parameter its owner, and an array, pointer, primitive or `Nullable<T>` `null`.
`GetInterfaces()` and `GetInterface(string)` return the interfaces it
implements, its own and its base types', and `GetNestedTypes()` and
`GetNestedType(string)` its nested types, by visibility. A generic parameter
answers `GenericParameterPosition` and `GenericParameterAttributes`, is a value
type based on `ValueType` under the `struct` constraint and a class based on
`Object` otherwise; a class-type constraint does not change its `BaseType`,
and `GetGenericParameterConstraints()` throws `PlatformNotSupportedException`.

A program cannot create types at run time, so `MakePointerType`,
`MakeByRefType` and `MakeGenericType` return the type the program has with that
element or arguments, and throw `PlatformNotSupportedException` for one it does
not use. `MakeArrayType` returns the program's own array type of the element
when it has one, and otherwise an array type of the element and rank (one to
three) that answers as that array type does.

`Array.CreateInstance` and `Array.CreateInstanceFromArrayType` create an array
of any reference type, of the ranks the program creates arrays of. An array of a
reference type the program has no array type of shares one compiled form per
rank, which keeps its element type, as Native AOT shares one form across arrays
of references: casts, stores, copies, `GetType()` and the array's interfaces
answer as for an array of that element. An array of a value type is created for
the value types the program names with `typeof` (including as a type argument,
such as `typeof(Point?)` or `typeof(IEnumerable<Point>)`) and those whose arrays
it uses; for any other value type they throw `NotSupportedException`, as Native
AOT does for an array it did not compile.

`Type.Assembly` and `Assembly.GetAssembly(Type)` return one `Assembly` per
assembly, so assemblies compare and key as on .NET; an array's or constructed
type's assembly is its element's or definition's.
`Assembly.GetExecutingAssembly()` returns the calling method's assembly and
`GetEntryAssembly()` the entry point's. `GetTypes()` lists the assembly's type
definitions, `DefinedTypes` the same as `TypeInfo`s, and `GetExportedTypes()` its
visible ones. An assembly answers as a
NativeAOT one does: its `Location` is empty, and its one module, which
`Type.Module`, `ManifestModule` and `GetModules()` return, has the name
`<Unknown>` and the assembly's file name as its `ScopeName` (`<Unknown>` without
the sidecar). `AppDomain.GetAssemblies()` and `Assembly.Load(name)` answer for
the assemblies compiled into the program. `GetManifestResourceNames()`,
`GetManifestResourceStream` and `ResourceManager(string, Assembly)` read an
assembly's embedded resources, which a program carries only when it reaches a
resource API. An assembly's own attributes can be read for a sealed attribute
type, such as `AssemblyInformationalVersionAttribute`, from an assembly the
compiler can see. `GetCallingAssembly()`, referenced assemblies,
`ModuleVersionId` and metadata tokens are outside the profile.

The lists and lookups (`GetInterfaces`, `GetNestedTypes`, `GetTypes`, the
`Make*` methods and the name lookups) see the types the program uses: the
compiler leaves every other type out of the program, so one nothing references
is not listed or found, and an open generic definition or a generic parameter
lists no interfaces. Lists come in type ID order, not metadata order. All of
it comes from one bit-packed table with a few bits per type, and each part past
a type's kind, base type and assignability is in it only when a program reads
it.

Member information comes only from what the compiler sees: a `MethodInfo`,
`PropertyInfo` or `FieldInfo` exists for a member the program names, as an
expression tree's `x => x.Name` does, and a delegate type's `Invoke` signature
for a delegate type the program names. So `Delegate.DynamicInvoke` works on a
value of its own delegate type (`Func<int, int> f; f.DynamicInvoke(1)`). It
checks the arguments against the type of the variable: an `Action<object>` in an
`Action<string>` variable takes a string there, where desktop .NET takes any
object. On a
value typed `Delegate` or `MulticastDelegate`, whose type only the run knows,
it runs a parameterless `Action`, or a parameterless `Func<T>` whose `T` is a
reference type, and throws `PlatformNotSupportedException` for any other
delegate. `Expression.Invoke` of a
lambda expression works, and of any other delegate-typed expression throws
`PlatformNotSupportedException`.

`Type.GetMethod(name, bindingAttr, binder, types, modifiers)` on a `typeof(X)`
receiver, whose name, flags and parameter types are constants (`typeof(T)`, or
`typeof(T).MakeByRefType()`), and whose binder and modifiers are null, returns
the `MethodInfo` desktop returns, found when compiling: the most derived
class's method of that name and those exact parameter types, a private or
static one only on `X` itself, or null. Only a `typeof(X)` receiver written at
the call is answered. A `Type` that arrives any other way (`obj.GetType()`, an
argument, a field, a local or another call) is not, and the lookup on it throws
`PlatformNotSupportedException`: looking members up by name on any `Type` is
reflection NetWasm does not support, as trimmed and Native AOT apps cannot rely
on it for an unannotated `Type` either (the trimmer warns about those lookups).
On `typeof(X)` the lookup also throws
`PlatformNotSupportedException` where a method of that name and parameter count
that merely accepts those types, or a generic method of that name, could change
the binder's answer, for a generic type definition such as `typeof(List<>)`,
and for flags other than `DeclaredOnly`, `Instance`, `Static`, `Public` and
`NonPublic`.

`Type.GetProperty` and `Type.GetField` are answered the same way, on a
`typeof(X)` receiver only, when their name is a constant, with constant flags
(`GetField(name)` and `GetProperty(name)` use `Instance | Static | Public`), and
for `GetProperty` a constant return type and index parameter types
(`typeof(T)`, `new[] { ... }`, `Type.EmptyTypes`) and a null binder and
modifiers. `GetField` returns the most derived field of that name the flags
find. `GetProperty` returns the `PropertyInfo` of the one signature the visible
properties of that name share (a derived property that overrides or hides one
of the same type replaces it), or, with index parameter types, of the indexer
whose index parameters are exactly those types, or null. As with `GetMethod`, a
private or static member counts only on `X` itself. Unsupported flags, a
non-constant argument, and a property lookup the binder would decide otherwise
throw `PlatformNotSupportedException`: properties of that name with different
signatures (desktop throws `AmbiguousMatchException`, or binds by assignability
when a return type is given), and an indexer that merely accepts the index
types. `TypeInfo.GetDeclaredProperty` and `GetDeclaredField` and
`RuntimeReflectionExtensions.GetRuntimeProperty` and `GetRuntimeField` pass the
name on from library code, so they are not answered, as `GetDeclaredMethod` and
`GetRuntimeMethod` are not. Any other member lookup on a `Type` (`GetMethods`,
`GetProperties`, `GetFields`, and these three on any receiver but `typeof(X)` or
with a non-constant argument) throws `PlatformNotSupportedException`. A program
carries a `MethodInfo`, `PropertyInfo` or `FieldInfo` only for the members such
a lookup names. The answer describes the member (its name, type, declaring type
and parameters); `MethodInfo.Invoke`, `PropertyInfo.GetValue` and `SetValue` on
it still throw `PlatformNotSupportedException`.

## Complete / supported package profiles

### `System.IO.Hashing` and `System.Formats.Cbor`

Microsoft's System.IO.Hashing and System.Formats.Cbor 11.0.0 run on NetWasm as
published, on wasm32 and wasm64: every hash with its streaming and stream
APIs, and CBOR writing and reading in every conformance mode, match desktop
.NET 11. Under the default `UseSystemResourceKeys=true`, CBOR's error messages
read as resource keys; set it to `false` for the full messages.

### SDK/templates package acceptance

The immutable `NetWasm.Ref`, SDK, runtime-pack, and template package graph
passes the package-only developer-loop gate for `dotnet new`, restore,
dual-target library builds, `dotnet build`, `dotnet run`, portable publish,
pinned `jco` browser translation, and clean. The generic VSTest bridge and
TUnit package also pass `dotnet test` integration for `net10.0-netwasm` test
projects. Applications, libraries, TUnit projects and `dotnet watch` are tested
with `net11.0-netwasm` too, and with both frameworks in one project.

The SDK, runtime packs and templates are released for the `net10.0-netwasm` and
`net11.0-netwasm` target frameworks (and the deprecated `netwasm0.1`). Every
NetWasm project references NetWasm.App, the framework's in-box assemblies, as a .NET project references Microsoft.NETCore.App; the
library and test packages below that are not part of it are published
separately.

| Package profile | Supported boundary |
| --- | --- |
| Reflection-free dependency injection | `NetWasm.Microsoft.Extensions.DependencyInjection` and its Abstractions package provide generated activation, keyed/sequence services, scopes and package-owned open-generic closure. Runtime reflection, dynamic activation and runtime generic construction remain outside the profile. |
| `System.Xml` | NetWasm.App's `System.Xml` provides the selected reflection-free readers/writers, DOM, XPath, LINQ to XML, interpreted transforms and primitive serialization. Its `System.Xml.Schema` is .NET's: schema sets compile, and `XmlReader` and `XmlDocument.Validate` validate documents against XSD types, facets and content models as desktop .NET does, with validation messages given as resource keys under the SDK's `UseSystemResourceKeys` default. Writing a schema out (`XmlSchema.Write`) needs the reflection-based `XmlSerializer` and throws `PlatformNotSupportedException`. Nonprimitive runtime serializer discovery and ambient network/filesystem resolution remain excluded. |
| WASI-only HTTP (`System.Net.Http`) | NetWasm.App's `System.Net.Http` provides upstream's `HttpClient` over a `wasi:http` 0.3 client transport for wasm32 components and NetWasm's Node.js and browser hosts, with no framework `[JSImport]`, and binds an `<OutputType>Component</OutputType>` HTTP service's `Handle(HttpRequestMessage)` to `wasi:http/handler`. Its public surface is .NET 11's: synchronous content serialization, the version policy, non-validated headers and the compressed contents; `SocketsHttpHandler` is upstream's, over `wasi:sockets` and `wasi:tls` without HTTP/3 (`IsSupported` is false only in a browser), while `HttpClientHandler`, and so a plain `HttpClient`, stays on `wasi:http`; Zstandard content is not supported. Canceling a request in a component that jco runs on Node.js throws, but the request goes on: its preview3-shim cannot stop one. wasm64 Component packaging remains externally blocked. |
| TUnit | The `NetWasm.TUnit.*` packages provide the generated catalog, sequential runner and `dotnet test` integration. A later upstream contribution is a separate decision. |

### Compiler and SDK capability acceptance

| Area | Supported boundary |
| --- | --- |
| Bounded custom attribute queries | Queries on a type, an assembly or a module the compiler can name, with any filter (an attribute type, an interface or none) through every overload, `DescriptionAttribute`, and user-defined attributes, including closed generics, are available on raw wasm32/wasm64 and component wasm32. Targets must be statically bounded; there is no runtime metadata database or preserve-everything fallback. See the [query profile](custom-attributes.md). |
| Static native C interop | Ordinary `LibraryImport` and bounded raw `DllImport` declarations link declared Wasm `.a` providers. The supported profile covers scalar/pointer/byref calls, by-value structs/unions, counted arrays, UTF-8 strings, `SafeHandle` inputs, results, `out` and `ref` parameters, what `LibraryImport`'s generated code converts (strings by reference, `bool` and `string` arrays, custom marshallers), raw `DllImport` marshalling of strings, also by reference, `StringBuilder`, `bool`, `char`, handles, `HandleRef` and arrays, pinned or with their elements converted, as desktop .NET's runtime marshalling does it, `SetLastError`, `UnmanagedCallersOnly` callbacks taking scalars, pointers and structs, and calls through `delegate* unmanaged` function pointers and delegates made over a native function's pointer, and native pointers that `Marshal.GetFunctionPointerForDelegate` makes for managed delegates, which a raw `DllImport` also takes and returns itself, in a struct's fields too, across ordinary app, library, and test consumers on wasm32 and raw wasm64. Dynamic loading, the rest of runtime marshalling (other classes and custom marshalers), the `Fastcall` and `Swift` calling conventions, native threads, and direct C++ ABI remain excluded. See the [static native profile](corelib-runtime.md#static-native-interop). |
| Compression (`System.IO.Compression`) | `DeflateStream`, `ZLibStream`, `GZipStream` and `BrotliStream`, the Deflate, ZLib, GZip and Brotli encoders and decoders, `ZLibCompressionOptions`, and ZIP's Deflate and Deflate64 entries run .NET's own code over zlib-ng 2.2.5 and Brotli 1.1.1, the releases .NET 11 uses, compiled to WebAssembly for wasm32 and wasm64. Output matches .NET 11 byte for byte at every level. A program links the native codec code only when it uses a codec, and only the codec it uses. Zstandard throws `PlatformNotSupportedException`, as in .NET's WebAssembly builds. |
| TAR archives (`System.Formats.Tar`) | `TarReader` and `TarWriter` read and write V7, Ustar, PAX and GNU archives on any stream, every entry type included, as .NET 11 does. `TarFile`, `TarWriter.WriteEntry` from a file and `TarEntry.ExtractToFile` work within the directories the host grants: regular files, directories and symbolic links, with modification times. NetWasm's files have no permissions, owners, hard links or device numbers, so an entry made from a file has mode `rw-r--r--` (a directory `rwxr-xr-x`), as a 022 umask leaves new files, uid and gid 0 and no user or group name, and extraction applies no mode. Extracting a hard link with `TarHardLinkMode.PreserveLink`, the default, throws `IOException` (`TarHardLinkMode.CopyContents` works), and extracting a device or FIFO throws `InvalidOperationException`, as on Windows. A FIFO, socket or device on disk is read as a regular file, since NetWasm's file system can't tell them apart. PAX extended headers are named with process ID 0 (`PaxHeaders.0`), as a NetWasm program has no process ID. |
| Cryptography (`System.Security.Cryptography`) | Ciphers (AES, TripleDES, DES, RC2, AES-GCM, AES-CCM, ChaCha20-Poly1305), RSA, DSA, ECDsa, ECDiffieHellman and X.509 (certificates, PKCS#12 and PKCS#7, chain building with custom trust) run .NET's Linux implementation over OpenSSL 3.5, compiled to WebAssembly for wasm32 and wasm64. Output matches .NET 11 on Linux. Hashing (MD5 included), HMAC, PBKDF2 and random numbers are .NET's managed WebAssembly implementation, so a program that uses only those links no OpenSSL. `CryptoConfig.CreateFromName` creates those managed algorithms by name, matching names as desktop does, and returns null for the others. OpenSSL's random generator draws from the platform's random source and its clock from the program's clock grants. Certificate files and the system trust store are read through the host's file system; the store defaults to `/etc/ssl/certs` and `/etc/ssl/cert.pem`, which the host must make visible, and `SSL_CERT_DIR` and `SSL_CERT_FILE` choose another place. OID friendly names come from .NET's own table. AIA, CRL and OCSP downloads are not made, so revocation checking works offline. `SslStream` runs over the host's `wasi:tls`, as the [WASI-backed .NET surface](#wasi-backed-net-surface) describes. |
| Portable diagnostics | `DiagnosticSource`, `Activity`, context propagation and Metrics run in process under the single-reactor contract. `Debug` exposes the ten documented assertion, failure and `WriteLine` overloads: retained calls are conditional on `DEBUG`, failures throw catchable `InvalidOperationException`, and output uses standard error. Debugger attributes retain ordinary metadata and string-valued contracts, but resolving a `Type` to an assembly-qualified debugger name fails with `PlatformNotSupportedException`. OS tracing, attached-debugger/provider behavior, background exporters, process/runtime metrics and reflection payload inspection are excluded. |
| `System.Uri` | The portable parsing, resolution, escaping, `UriBuilder` and IDN/IRI profile. |
| Credentials | `NetworkCredential` retains string-based username, password and domain values, with null values normalized to empty strings. `ICredentials` and `ICredentialsByHost` lookup return the same credential object without validating or contacting the endpoint. `SecureString` constructors, `SecurePassword` and secure-string marshaling are outside this profile. |

## SIMD

Code runs on WebAssembly's 128-bit SIMD. `Vector128.IsHardwareAccelerated` and
`Vector.IsHardwareAccelerated` are true; `Vector128<T>`, `Vector<T>` and
`System.Runtime.Intrinsics.Wasm.PackedSimd` lower to Wasm SIMD instructions,
with vector values in `v128` locals; and CoreLib's vectorized helpers (span
searches and comparisons, `SearchValues`, `Ascii`, `Base64`, the
`System.Numerics` vector types) take their vector paths. `PackedSimd` has the
members .NET 12 gives it, `Shuffle` of two vectors included. At every level but
`None` and `O0` the compiler also vectorizes element-wise loops, folds sum,
minimum, maximum and bitwise reductions (`NetWasmManagedLoopVectorization`), and
vectorizes loops with conditions: searches, counts and sums of the elements that
match (`NetWasmManagedConditionalLoopVectorization`).

x86 and Arm intrinsics report `IsSupported` false, as they do on other hardware,
so their guarded paths drop out of the program. `Vector64<T>`, `Vector256<T>`
and `Vector512<T>` are not accelerated.

WebAssembly's relaxed SIMD instructions are off by default.
`NetWasmRelaxedSimd=true` uses them for the vector operations .NET leaves to the
hardware, and makes .NET 12's `System.Runtime.Intrinsics.Wasm.RelaxedSimd`
available; see [relaxed SIMD](optimization.md#relaxed-simd).

## Debug information (DWARF)

Debug builds carry debug information (`NetWasmDebugInfo`, on by default in
Debug and off in Release): a name section naming each managed method and, with
the managed stack-trace instrumentation that Debug also turns on, DWARF line
information that maps the code to the C# lines it came from. Components, raw
modules and JavaScript modules keep it. Wasmtime's trap backtraces show the
managed frames with their files and lines, and LLDB under Wasmtime sets
breakpoints on C# lines, steps and shows backtraces. See
[debugging with Wasmtime and LLDB](diagnostics.md#debugging-with-wasmtime-and-lldb).

A Release build carries debug information only when `NetWasmDebugInfo` is set,
and its lines need `NetWasmManagedStackTrace` too. Frames of libraries that link
their sources by URL (Source Link), NetWasm's own included, are named without
lines.

Not supported yet:

- Variables and types. A debugger shows frames and lines, not locals,
  parameters or the contents of objects.
- Debugging in the browser, through Chrome's DWARF support.
- Debugging from Rider or Visual Studio: breakpoints, stepping, call stacks,
  Locals and Watch in the IDE.

## Non-collecting Bump allocator

NetWasm supports an opt-in `Bump` production collector for applications whose
lifetime and total allocation are bounded by design. Allocation advances
monotonically through lazily allocated chunks and does not reclaim managed
objects during execution. It is suitable for one-shot tools, plugins that
finish and unload, and process-per-job workers with a known memory bound. It is
also useful as a no-collection control when diagnosing collector-sensitive
behavior, but diagnostics are not its only intended use.

Select it with `NetWasmGarbageCollector=Bump`. Memory grows until the application
ends or the Wasm memory limit is reached. No object becomes unreachable to
Bump, so finalizers never run and weak references never clear; programs that
use them build and run as with any collector. Compact remains the default
precise tracing collector, NetWasmGC the throughput-oriented one, and
NetWasmGen, NetWasmGC with generations, the opt-in one for programs that keep a
large set of objects alive.

## External toolchain blocker

### wasm64 Components, `cm64p2`, and `NW1010`

NetWasm can compile and run wasm64 core modules through the raw-core host
boundary. It cannot currently produce a wasm64 WebAssembly Component. The
required external Memory64 Component path, commonly identified by the `cm64p2`
canonical target name, does not yet provide the complete encoder, validator,
runtime, and browser-tooling support required to package and execute the
Component.

For that request, the compiler reports [`NW1010`](diagnostics.md#compiler-diagnostics)
and produces no component. It never silently changes the request to wasm32.
Use wasm32 for the current Component flow, or wasm64 as an explicit raw core
module with its own host contract.

WASI 0.3 does not remove this blocker. A wasm32 WASI 0.3 transport evolution is
independent of `cm64p2`: it neither solves nor waits on the missing Memory64
Component encoder, Canonical ABI support, runtime support, validation, and
browser tooling. NetWasm's Component contract is WASI 0.3, which does not make
wasm64 Component output available.

## Intentionally unsupported

The following are outside the closed-world, single-reactor platform profile:

- broad runtime reflection, reflection-driven serialization or activation,
  runtime code generation, `dynamic`, runtime assembly loading, and
  runtime-created generic types; expression nodes outside the bounded
  [managed-interpreter profile](expression-trees.md) remain unsupported;
- generic instantiations that grow without bound through their own code, which
  a closed world cannot follow to the end. The compiler stops such growth after
  four levels, and after sixteen grown instances of one method; a program that
  reaches a stopped instance throws `NotSupportedException`.
  PLINQ's sorts and joins are the main case: a sort with four `ThenBy` keys and
  joins of joins work;
- managed threads, workers sharing a managed heap, a managed thread pool,
  `Task.Run`-style parallel work, blocking waits, and cross-thread memory-order
  guarantees;
- a multi-threaded runtime profile. The concurrent collections
  (`System.Collections.Concurrent`) and the synchronization types are available,
  but every caller runs on the one reactor;
- implicit DOM, fetch, storage, or other browser capability access. Use explicit
  application JavaScript imports for browser-specific services, WIT for a
  declared portable service, or WASI for a standardized capability;
- ambient desktop filesystem, process, registry, sockets, proxy, certificate,
  and OS-discovery behavior. A selected capability may be added only through a
  documented WASI/WIT contract; and
- implicit culture/ICU data, culture-sensitive collation, and host timezone
  databases. The base text profile is ordinal and timezone data is an explicit
  deployment asset.

Some compatibility declarations may compile but throw
`PlatformNotSupportedException` or `NotSupportedException` when their behavior
is outside this profile. The [CoreLib/runtime compatibility](corelib-runtime.md)
page records the governing boundary, and [compiler diagnostics](diagnostics.md)
records every current NetWasm-specific diagnostic.
