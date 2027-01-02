# Compiler diagnostics

## Managed exceptions and diagnostic profiles

NetWasm does not promise desktop .NET exception diagnostics. Managed exception
control flow is separate from optional rich reports and stack instrumentation.
The size-first Release profile normally leaves those optional features out.

| SDK property | Debug default | Release default | Purpose |
| --- | --- | --- | --- |
| `NetWasmStructuredDiagnostics` | `true` | `false` | Structured managed failure reporting for the selected execution contract |
| `NetWasmManagedStackTrace` | `true` | `false` | Managed stack instrumentation and the frame names in `<program>.wasm.method-symbols`; also backs `System.Diagnostics.StackTrace` and `StackFrame` |
| `NetWasmTypeNames` | `Full` | `Full` | Which type names `<program>.wasm.type-symbols` holds. `Full`: those of every type whose name the program can read, which a program that reads a name loads; a program that reads none carries neither the names nor their loader. `ExceptionTypeNamesOnly`: only the exception types', for the host's crash reports. `None`: no file. Without the names a type reads `type#<id>`, and looking a type up by name (`Type.GetType(string)`, `Assembly.GetType(string)`, `GetNestedType(string)`, `GetInterface(string)`) throws `PlatformNotSupportedException`. An assembly's name does not depend on it: a program that reads one carries its assemblies' names |
| `NetWasmDebugInfo` | `true` | `false` | Debug information in the output: each managed method's name, and with `NetWasmManagedStackTrace` DWARF lines that map the code to its C# source lines, which debuggers and Wasmtime's trap backtraces read; see [debugging with Wasmtime and LLDB](#debugging-with-wasmtime-and-lldb) |

The switches are independent. Enable the desired features explicitly, for
example for an application that needs rich Release diagnostics:

```xml
<PropertyGroup Condition="'$(Configuration)' == 'Release'">
  <NetWasmStructuredDiagnostics>true</NetWasmStructuredDiagnostics>
  <NetWasmManagedStackTrace>true</NetWasmManagedStackTrace>
</PropertyGroup>
```

Setting either property to `false` also overrides its Debug default. These
features are pay-as-you-use and do not enable reflection or general runtime
type discovery. Do not require desktop-style messages, formatted exception
text or stack frames from a deployment whose selected profile omits them.

Supported interop boundaries can still expose a managed type ID, the type's
name from `<program>.wasm.type-symbols` and the stored message when available.
Unless built with `NetWasmTypeNames=None`, every build writes the names of its
exception types to that file, so a host's crash report names the type even when
the program itself reads `type#<id>`. A host reads the file once at startup.
When the deployment has none, or it cannot be read, the report names the type
`type#<id>` and the host carries on. Turning diagnostics off is not a
security guarantee that application messages are erased. JavaScript managed
error payloads preserve the stored nullable message, not a synthesized result
of the managed `Exception.Message` getter. Null and an explicitly empty string
remain distinct. The public JavaScript error uses the available message, then
the mapped type name, then a generic export-failure fallback. Stack details
depend on the selected instrumentation/symbols. Applications should inspect
the supported payload rather than assume desktop `Exception.ToString()` output.

A faulted `Task` whose exception nothing observes writes one line, "NetWasm: an
unobserved managed Task exception was finalized", to standard error when it is
collected. Handle `TaskScheduler.UnobservedTaskException` to receive the
exception itself.

## Program sidecars

A build writes a program's optional data beside it, each file named after the
program:

| File | Holds | Written |
| --- | --- | --- |
| `<program>.wasm.type-symbols` | Type names by runtime type ID | Unless `NetWasmTypeNames=None`: the exception types; with `Full`, the default, also every type whose name the program can read. That is every type when it looks types up by a name or lists them |
| `<program>.wasm.method-symbols` | Stack frame names by method ID, with file and line in Debug | With `NetWasmManagedStackTrace` |
| `<program>.wasm.tz-info` | Time zone data | When local time is reachable; see [timezone assets](timezone-assets.md) |

The host of a program that opens no files and reads no names itself reads only its exception types' names, so
the site of a page, worker, command, Node.js or custom host then has them as JSON, in
`<program>.wasm.type-names.json`, instead of `type-symbols`. A hot-reload build
always has `type-symbols`.

A generated page, worker, command, Node.js or custom host contains the
code that reads `method-symbols` only when the build writes that file.

The deployment manifest records each file. The program opens them read-only
from one guest directory, `/netwasm-sidecars/`, under the names the build gave
them: `App.wasm` opens `/netwasm-sidecars/App.wasm.type-symbols`. NetWasm's
JavaScript hosts mount them there, and hand a JavaScript module's symbols files
to the program themselves. A module compiled with `nwc` for a JavaScript host of
your own opens them all. Under Wasmtime, mount the folder that holds
the program:

```sh
wasmtime run --dir bin/Debug/net10.0-netwasm::/netwasm-sidecars bin/Debug/net10.0-netwasm/App.wasm
```

A program that reads type names (built with `NetWasmTypeNames=Full`, the default), or
built with `NetWasmManagedStackTrace`, reads its symbols files at startup. A component without a process entry reads them
when its code first needs a name, in a call to one of its exports, and the Component Model never lets a
synchronous WIT function wait, so a component that exports one (rather than an
`async func`) reads none and its names read `type#<id>`; a JavaScript module
still reads them. Each file carries the build ID of the program that
wrote it. If a file is missing, unreadable, malformed or from another build, the
program writes one line to standard error, for example
`NetWasm: skipped /netwasm-sidecars/App.wasm.type-symbols (the host mounts no /netwasm-sidecars directory); type names read as type#<id>.`,
and runs as if it was built without that file: names read `type#<id>`, looking
a type up by name throws `PlatformNotSupportedException`, and frames read
`method#<id>`. Without its time zone data, a program runs in UTC and finds no
zone but UTC's, as desktop .NET does without its zoneinfo directory.

## Debugging with Wasmtime and LLDB

A Debug build carries debug information (`NetWasmDebugInfo`): the name of each
managed method and, because Debug also turns on `NetWasmManagedStackTrace`,
DWARF line information that maps the code to the C# lines it came from.
Wasmtime's trap backtraces show both:

```sh
WASMTIME_BACKTRACE_DETAILS=1 wasmtime run --dir bin/Debug/netwasm0.1::/netwasm-sidecars bin/Debug/netwasm0.1/App.wasm
```

```text
error while executing at wasm backtrace:
    0:   0x7dba - App.Program.Fail
                    at /src/App/Program.cs:17:0
    1:   0x7cdf - App.Program.Main
                    at /src/App/Program.cs:10:0
```

LLDB debugs the program by C# line under Wasmtime, with line breakpoints,
stepping and backtraces:

```sh
lldb -o 'settings set plugin.jit-loader.gdb.enable on' -o 'breakpoint set --file Program.cs --line 10' -o run \
  -- wasmtime run -C cache=n -D debug-info=y -O opt-level=0 \
  --dir bin/Debug/netwasm0.1::/netwasm-sidecars bin/Debug/netwasm0.1/App.wasm
```

Keep `-C cache=n` while debugging: a run under LLDB with a breakpoint set can
store the breakpoint in Wasmtime's compilation cache, and later runs without
the debugger then stop with `SIGTRAP`.

Source paths are relative to the project directory, which the debug
information names. Code whose source a library links by URL (Source Link,
as NetWasm's own libraries do) keeps its method names but has no lines, since
a debugger cannot open a URL as a file. LLDB has no C# support and shows the
frames as C++.
Variables and types are not described yet. CoreLib's lines name its sources by
Source Link URL, which LLDB does not download. Release builds carry no debug
information unless `NetWasmDebugInfo` is set, and its lines need
`NetWasmManagedStackTrace` too: they come from the stack-trace instrumentation.
With `NetWasmDebugInfo`, `Os` and `Oz` do not merge
[similar functions](optimization.md#similar-functions), so that each method has
its own code to step through.

## Compiler diagnostic format

The diagnostic format is `NWdddd: [Type::Method IL_000a:] message`; the
reserved `GenericExpansion` code is formatted as `NWA2001`. The complete enum
is defined in `NetWasm.Compiler.Core`.

For current product status, including the wasm64 Component Model boundary
reported by `NW1010`, see the [support status and roadmap](support-status.md).

| Code | Exact scope | Cause and action |
| --- | --- | --- |
| `NW1000` `InvalidCommandLine` | `nwc` command line, response files and export selection | Unknown/missing/repeated/malformed options, an unreadable response file, invalid target, platform or method syntax, or duplicate export. Correct the command (`Namespace.Type::Method`; platform `wasm32` or `wasm64`). |
| `NW1001` `UnsupportedCil` | CIL dispatch/lowering, exception lowering, module-data emission, and unsupported address/atomic/calli shapes | Valid CIL has no current lowering. Rewrite the reachable code or library to a supported shape; retain method/IL location when reporting an expected feature. |
| `NW1002` `InvalidCil` | Method-body decoding, token decoding, stack validation, CFG and exception-region validation | The body/token stream is malformed. Rebuild with a conforming compiler or remove the malformed method; do not treat malformed input as a feature gap. |
| `NW1003` `UnsupportedMetadata` | Metadata, interop declarations, closed-world analysis, and type/layout resolution | Readable metadata uses an unsupported signature/token/layout, open generic body, or interop shape. Compile against NetWasm's framework (NetWasm.App), close generics, or adapt the API shape. |
| `NW1004` `AssemblyResolution` | Assembly/type/method/field/reference-closure resolution | A required, ambiguous, unresolved, or forbidden desktop identity was found. Pass the complete matching `--reference` closure and avoid desktop references. |
| `NW1005` `DuplicateAssembly` | Input/reference loading | Two loaded assemblies have one identity. Remove one copy. |
| `NW1006` `InvalidEntryPoint` | Entry lookup and Wasm entry validation | `--entry` is absent/non-unique or is not static `int Method(int)`; a Wasm entry cannot return a managed value type. Select a valid entry or use an explicit export/WIT export. |
| `NW1007` `IrreducibleControlFlow` | Control-flow structurization | A valid method graph cannot be represented by the current structured Wasm lowering. Rewrite the reachable control flow. |
| `NW1008` `RuntimeContract` | Layout/runtime-state and Wasm emission lookups; members the compiler calls in its core library | A compiler-generated function index, layout, exception object, or scalar memory contract is absent/inconsistent, or a core library type lacks a method or field the compiler calls (or defines it twice), which the message names: the core library does not match the compiler, as with a core library built from other sources or by another release. Use the core library that ships with the compiler; otherwise report compiler/runtime state with the complete command. |
| `NW1009` `ComponentContract` | WIT reading/validation, world selection, component reachability, and binding conflict checks | WIT is absent/ambiguous/async, bindings are outside the selected world, or exports conflict. Select one supported synchronous world and align declarations/options; for a binding outside the world, the message names the interface the program reaches and the `import` or `export` line that adds it. |
| `NW1010` `ComponentToolchain` | Component capability checks and external `wasm-tools`/`wasm-merge`/`wasm-opt` execution | A tool is unavailable/fails, or wasm64 Component packaging is unsupported. Install/verify pinned tools or use wasm32 for Components; wasm64 is never silently downgraded. |
| `NW1011` `CompilerInvariant` | Metadata, reachability, structured-program, layout, roots, emission, and complexity validators; any unexpected exception | Compiler state violated an internal invariant, or the compiler failed with an unexpected exception. A failure while lowering or emitting a method names the method and its package. Report it as a compiler defect, not an ordinary compatibility error, with the lines after the error: its stack trace and, from the Native AOT `nwc`, each frame's offset into it. If the message names `NetWasmManagedUntakenBranchElimination`, set that property to `Disabled` to build the program until the defect is fixed. |
| `NW1012` `NativeInterop` | Static native declarations, ABI layouts, imports, callback exports, and reachability | A reachable declaration is outside the documented static C profile or conflicts with another export. Use a supported shape or isolate it from the closed world. |
| `NW1013` `FunctionLimit` | Module encoding, right after emission and before linking or optimization | A method compiles to a WebAssembly function past a limit browsers, Node and Wasmtime put on one function: a body larger than 7,654,321 bytes, more than 50,000 locals (its parameters among them) or more than 1,000 parameters. When inlining made a method's function too large, the compiler first compiles it again with nothing inlined into it, so the diagnostic means the method is over the limit on its own. It names the managed method and the limit | Split the method, for example a large generated initializer, into smaller methods, or pass many values in an array or an object |
| `NW1014` `HostFailure` | `nwc` reading inputs and writing outputs | An I/O or access error outside the compiler, such as a missing input or an unwritable output directory. Correct the path or permission the message names. |
| `NW1015` `PlatformService` | Preparing compilation, before reachability | A `NetWasmPlatformServiceAttribute` binding is invalid: it names a type that is not a platform service contract, binds one contract twice, binds an implementation that is an interface, abstract, a value type, generic, lacks a public parameterless constructor or does not implement the contract, or binds `ITimerScheduler` in a program with WASI, whose timers run on the Component Model's event loop | Correct the attribute the message names |
| `NW1016` `MissingApi` | Warning, after reachability; an error with `NetWasmMissingApiAsError` | A reached method names a type its assembly does not have, or a method or field its declaring type does not have: the selected implementation has no type of that name, or no member matching the requested name, signature, static/instance shape and generic arity. The method compiles to a body that throws `TypeLoadException`, `MissingMethodException` or `MissingFieldException` when called, as .NET throws when it first compiles such a method and Native AOT compiles it to a throw. A method nothing reaches costs nothing. Check that package and implementation versions agree. If they do, use a supported API or an alternative library path, or leave the call unreached. Adding unrelated references does not supply a missing member on an already resolved type. Set `<NetWasmMissingApiAsError>true</NetWasmMissingApiAsError>` to fail the build instead. |
| `NW1017` `UnlinkedNativeLibrary` | Warning, after reachability | A reached P/Invoke names a native library that no `NativeLibrary` item provides, so it compiles to a body that throws `DllNotFoundException` when called. Reference the package or `NativeLibrary` item that provides the library, or leave the call unreached. See [static native interop](static-native-interop.md#library-and-package-propagation). |
| `NW1018` `DeclinedJavaScriptBinding` | Warning, while preparing compilation, in a program a JavaScript host runs | A library built for the browser carries a `[JSImport]` or `[JSExport]` that .NET's JavaScript generator wrote, with a shape NetWasm's JavaScript interop does not take, such as an export with a delegate parameter. The method stays ordinary code: JavaScript cannot call the export, and calling the import throws `PlatformNotSupportedException`. See [JavaScript interop](javascript-interop.md#libraries-built-for-the-browser). |
| `NW1019` `UnplannedAttributeQuery` | Warning, after reachability | A reached attribute query (`IsDefined`, `GetCustomAttribute`, `GetCustomAttributes`) that the compiler cannot answer keeps its run-time path, which throws `PlatformNotSupportedException` when reached. The reasons: an attribute it selects cannot be built, such as one whose named argument has no settable member in the library the program runs with; its filter, or its module target, is known only at run time; its target is an assembly known only at run time and its filter is not one sealed attribute type, or the program creates an `Assembly` class of its own; its target is a member other than a type (a method, property, field, event, constructor or parameter) or an open generic type; a Type known only at run time is queried with a filter that takes every attribute (`object`, `Attribute` or an interface); or a delegate, a function pointer or a method handle (an expression tree) hides its arguments. The warning names the method whose code holds the query (its caller, where inlining moved it), the query, the reason and a fix. A query that throws what .NET throws first, such as `ArgumentNullException` for a null target, does not warn. Where the query dispatches on a target the compiler cannot name (an `ICustomAttributeProvider`, or a virtual member of `MemberInfo`, `Assembly` or `Module`) and the program creates a class that answers it itself, the warning says it throws only on the runtime's own reflection objects. |
| `NW1020` `UnreadableMemberAttribute` | Error, after reachability | A program depends on an attribute that can be read only through member reflection, which NetWasm does not have. System.Text.Json takes an enum's JSON names from its fields' `[JsonStringEnumMemberName]` on .NET; NetWasm's build takes them from `Enum.GetNames`, so a program that serializes an enum whose field carries the attribute would write and read that value under the field's own name. The build fails instead, naming the enum and each such field. Remove the attribute, or give the enum a `JsonConverter` that names its values. |
| `NW1021` `GenericRecursion` | Warning, after reachability | A method instance's generic instantiation grows through its own code (a generic method or type that reaches itself with a larger instantiation) more than four levels, or past the first sixteen grown instances of its method, so it is not compiled: calling it throws `TypeLoadException`, as Native AOT's IL3054 warns. Growth along one axis runs as deep as on Native AOT; growth along several axes at once can reach the sixteen first (two axes at depth four do). An instantiation the code writes out is never cut. Restructure the code around the recursion. |
| `NW1022` `CodeSplitting` | Warning, while splitting | With [code splitting](code-splitting.md) on, a `LazyModule.LoadAsync` call, or a call to a method marked `[LazyLoadForwarder]`, that the build cannot split: its body is not a lambda written at the call or the call also stores it in a field, its piece name is not a constant valid name, the piece would be empty, or the piece's analysis failed. Also a marked method whose attribute names a parameter it does not have, or whose body parameter does not come right after its piece parameter. The call runs its body from the main module, so the program behaves the same without the size saving. |
| `NW1023` `JavaScriptInteropWithoutHost` | Warning, after reachability, in a program no JavaScript host runs; an error with `NetWasmJavaScriptInteropAsError` | A program built as a WASI component reaches JavaScript interop: a `[JSImport]` of its own, one that .NET's JavaScript generator wrote for a library, or a `JSHost` or `JSObject` member. Each compiles to code that throws `PlatformNotSupportedException` when called, as .NET's JavaScript interop does off the browser, and the warning names each such method once, the same at every optimization level. Build with `NetWasmRawWasm=true` to run the program in a JavaScript host, or leave the call unreached. Set `<NetWasmJavaScriptInteropAsError>true</NetWasmJavaScriptInteropAsError>` to fail the build instead, naming every one. |
| `NW1024` `CodeSplittingWithoutJavaScriptHost` | Error, before compiling | `-codesplitting+` for a plain core module or a WIT world without the JavaScript export boundary, which no host would load pieces for: a project with `NetWasmCodeSplitting` that is not JavaScript-hosted (`NetWasmRawWasm` is not true). |
| `NW1025` `UndefinedUnsafeAccessor` | Warning, after reachability | A reached `[UnsafeAccessor]` declares a shape whose result .NET leaves undefined: a `ref`, `in` or `ref readonly` receiver whose `[UnsafeAccessorType]` names a class, for a method or a field, or an `in` receiver whose `[UnsafeAccessorType]` names a value type, for a field; or a method's return value whose `[UnsafeAccessorType]` names a type parameter (`"!0"`, `"!!0"`) that the accessor's instantiation makes a value type. Desktop .NET throws nothing there: the target gets the address of the accessor's own local as its object, so it reads and writes the wrong memory or the process crashes, the field reference points into a copy the next call overwrites, and the returned value's bits are taken for an object reference. NetWasm compiles the accessor to a body that throws `PlatformNotSupportedException` when called. An accessor nothing calls costs nothing. Pass a class receiver by value (`[UnsafeAccessorType("Name")] object`), reach a value type's field through a `ref` receiver of the value type itself, or declare a return value of a type parameter as that type parameter (`T`) instead of naming it. |
| `NW1027` `InvalidCallReplacement` | Error, while loading the program, before reachability | The list given to `nwc -callreplacements:` does not fit the program: an assembly it names is missing or was compiled again since the list was written, there is no call at the place it names, or the method to call instead takes or returns something else. The SDK writes the list on every build; if you write one yourself, write it again after each compile. |
| `NW1028` `BarebonesConstruct` | Error, before reachability, in a program built with `-barebones+` | C# makes an object that no `new` in the program shows and nothing would delete: a delegate, a closure, a box, a `params` array or a string. One error lists every site as method, source line (or IL offset without symbols) and construct. The check is the same at every optimization level. |
| `NW1029` `UntypedDelegateMarshalling` | Warning, after reachability | A reached call of `Marshal.GetFunctionPointerForDelegate(Delegate)` or `Marshal.GetDelegateForFunctionPointer(IntPtr, Type)` names no delegate type, so the build cannot compile the conversion, and the call throws `PlatformNotSupportedException`. .NET's analyzers warn with IL3050 at the same calls. Call the generic overload with the delegate's own type. |
| `NW1033` `HidingDelete` | Warning, in a program built with `-barebones+` | A class of the program, or a base of it, has an instance method `Delete()` that takes no arguments. C# then calls it for `value.Delete()`, instead of the `Delete` that runs the destructor and frees the object. Call `Memory.Delete(value)` to free one, or rename the method. |
| `NWA2001` `GenericExpansion` | Identifier formatting only; no current production emitter | The enum reserves this identifier but no current source path emits it. Preserve and report the exact value if observed. |

When available, method and IL offset are part of the diagnostic. The CLI also
accepts diagnostic-log, diagnostic-trace, stack-symbol, and source-provenance
paths; these are diagnostic artifacts rather than deployment outputs.

## Package compatibility failures

A missing API (`NW1016`) differs from a missing or ambiguous binding (`NW1004`).
The former means the compiler found the assembly but not the requested type, or
the declaring type but not the requested member contract; the method naming it throws when called, and the build warns. It can indicate a version mismatch or an API that the selected
implementation does not provide; it does not by itself identify a compiler bug.
Unsupported CIL, metadata shapes and static interop use their respective codes.
An internal invariant failure (`NW1011`) should be reported as a compiler defect.
At `O1` and above the compiler leaves out branches that no value in the program
takes, and checks the finished program for a value that does take one. When it
cannot rule that out, it compiles the program again with those branches kept.
Such a build takes about twice as long, and the program is a little larger.

A reached type cannot inherit from a base that the selected implementation seals.
That inheritance is rejected as unsupported metadata. Direct use of the sealed
type remains valid; the restriction concerns the deriving type's required contract.

When available, errors include the originating NuGet package ID/version and
selected asset, plus a requiring path from application code through library
methods, type requirements or containing fields. The path describes the known
compile-time requirement. It is not a managed runtime stack trace. Package details
can be absent for direct DLL references, and independently rooted requirements do
not invent an application caller.

## Compiler support bundles

Use `-diagnosticlog:<path>` when only the structured `ILogger` event stream
is needed. It writes flushed JSON Lines and is disabled when the option is
absent. A build passes it with
`dotnet build -p:NetWasmDiagnosticLogPath=<path>`. The log keeps Debug
entries and up; `-p:NetWasmDiagnosticLogLevel=<level>` (`-diagnosticloglevel`)
chooses `Trace`, `Debug`, `Information`, `Warning`, `Error` or `Critical`
instead. `Trace` adds an entry for each emitted function and each method's
metrics, which for a large program is most of the log: hundreds of megabytes.

The log also shows where a long or failing compile spends its memory. After
each compiler stage, and every 30 seconds while it runs, it records the
process's working set, its peak and the managed heap. While the compiler works
out which methods and types the program reaches, it records every 10 seconds
how many it has reached, how many are queued, and the generic methods and
types with the most instances, which is where an analysis that keeps growing
grows. Each entry is flushed as it is written, so a compile that runs out of
memory leaves these entries up to the failure. None of them appear in the
build's output.

For a reproducible compiler report, use `-diagnostictrace:<path>` and pass
each relevant source with `-source:<path>`. The compiler writes the primary
trace to `<path>` and progressive artifacts to `<path>.passes/`. That
directory includes the structured compiler log, normalized options,
toolchain provenance, copied source inputs, stage snapshots, emitted Wasm,
and a reproduction command. It is populated progressively, so early failures
still leave the artifacts reached before the failure.

Zip the trace file and its `.passes` directory together when reporting a
compiler defect. These opt-in artifacts can contain application source,
absolute paths, method names, compiler state, and exception details. Review
the archive before sharing it and use a private support channel when it
contains non-public code.
