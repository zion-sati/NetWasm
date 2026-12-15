# CoreLib and runtime compatibility

Applications compile against `NetWasm.CoreLib`, not desktop .NET reference
assemblies. NetWasm performs closed-world reachability and links reachable
managed/runtime code with `NetWasm.Runtime`; a namespace or copied source file
does not guarantee that every member is supported.

See the [support status and roadmap](support-status.md) for the canonical
implementation and qualification inventory, and the
[behavior-differences ledger](spec-deviations.md) for deliberate profile
choices and standards-permitted results.

The retained profile covers selected primitive and enum operations, invariant
ordinal UTF-16 strings and formatting, arrays/spans, selected collections,
delegates/value types, the bounded
[expression-tree interpreter](expression-trees.md), closed generic
specialization, exceptions and exact GC roots, browser-event-loop
`Task`/`ValueTask` and cancellation, selected date and time types, direct
JavaScript interop, WIT bindings, and the WASI 0.3 services behind files,
sockets, HTTP, clocks, randomness and streams.

### Queued tasks and waits

On `Exe` and `Component` outputs, the default task scheduler keeps the tasks
that `Task.Run`, `Task.Factory.StartNew` and task continuations queue, and the
host's event loop holds one entry for the whole queue. Each time the loop
reaches that entry, it runs the oldest task and, if more are waiting, puts the
entry back behind the loop's other ready work, so work already ready, such as
the continuations of awaits, runs between tasks.

A wait on a queued task that has not started, such as `Task.Run(...).Result`,
`Wait()` or `GetAwaiter().GetResult()`, runs it at once on the waiting code's
stack, as .NET's thread pool does. When the task is the one queued last, as
with `Task.Run(...).Result`, or the one queued first, as when waiting on tasks
in the order they were queued, the wait also takes it off the queue: once the
wait returns, nothing but the program's own references keeps the finished task
alive, so code that waits in a loop without yielding to the event loop does not
grow the heap. A task queued between others also runs at once, but it stays
queued, and alive, until its turn comes; it does not run again then.

Tasks run in the order they were queued. A task queued while the scheduler's
loop entry is already pending can run after other loop work posted in the
meantime; neither .NET nor NetWasm promises an order between tasks and other
event-loop work. A `CoreModule` output has no event loop of its own, and its
queued tasks run as soon as nothing else is running.

### Deep recursion and the engine's stack

Managed code runs on the JavaScript or WebAssembly engine's own call stack,
which Wasm code can neither read nor recover from exhausting: when it runs out,
the engine ends the program, and no `catch` block, managed or Wasm, sees it.

In a JavaScript host (a `JsModule` on a page, in a worker or in Node.js, and
raw output), `RuntimeHelpers.TryEnsureSufficientExecutionStack` asks the host,
which checks that 64 KiB of the engine's stack is left, the margin NativeAOT
keeps on 32-bit targets. `EnsureSufficientExecutionStack` throws
`InsufficientExecutionStackException` when it is not. Libraries that guard
their recursion with these checks, such as Regex's parser, analyzers and
`NonBacktracking` construction and `JsonElement.DeepEquals`, then fail with
that exception, which can be caught, instead of ending the program. Where .NET
would continue on another thread's stack (`CallOnEmptyStack` in Regex),
NetWasm has no other stack and throws the same exception.

The host checks by using the stack: it applies a function to enough
arguments to fill 64 KiB and catches the engine's error if they don't fit.
That costs about as much as the stack it tries, so one answer vouches for
further levels of recursion: while more than 320 KiB is left, for 256 levels,
assuming each uses at most 1 KiB of stack; closer to the limit for 128, 64 or
32, and in the last 32 KiB above the margin, for none. Regex's recursion uses
at most about 140 bytes per level, a seventh of that assumption. In Chromium,
Firefox and WebKit alike, a recursion that checks at every level is refused
with 63 to 64 KiB of the engine's stack left.

The compiler counts those levels. A method that checks the stack, by calling
one of the two checks, a method that only forwards one (as Regex's
`StackHelper` does), or a method inlined into it that checks, adds one to a
count in the runtime while it runs. A check passes without asking the host
while the count has risen no more than the levels the last answer vouched
for, however often the same levels check, as building a `Regex` does; a
recursion that goes deeper asks again. An answer also expires after four
checks for each level it vouched for, which bounds the stack the count can't
see, such as a method that recurses through a helper that checks and returns.
CoreLib trusts no answer beyond the host's largest grant (256 levels), and
takes any negative answer as a refusal. A host that runs a program that checks
must have loaded the probe: one that didn't fails before the program runs,
naming `engine-stack.mjs`.

A check then costs about 11 ns in Node.js. Building a `Regex` checks about a
hundred times, so it costs about 1.4 µs more; `NonBacktracking` also
checks while matching, each time it reaches a state it hasn't built yet. A
method that checks pays two small calls into the runtime each time it runs. A
program that never checks pays almost nothing: its code and its runtime are the
same as without this, and a published host bundles the probe only for a program
that checks (about 1 KB of minified JavaScript, in a page a file of its own),
so the host of one that never checks grows by only 79 bytes.

What a vouched check can't see is stack used without checking: if code that
never checks, such as JavaScript recursion calling back into .NET, uses most
of the margin after a check was vouched for, the next checks still pass, and
the engine can run out as before. The same goes for a 32-bit engine, whose
arguments take 4 bytes, so its margin is 32 KiB, and for a SpiderMonkey with
its JIT turned off, where arguments don't use the stack the probe measures.

The 64 KiB margin means slightly less depth is usable than before: a
`NonBacktracking` pattern nested 1,500 groups deep is now refused in Node.js,
where 1,550 used to fit and 1,600 ended the program.

A component (`Exe`, `Component`, `WitWebWorker`) has no such import, so both
checks always succeed there. Recursion too deep for the engine's stack ends
the command, and NetWasm's hosts report it as the host failure
`host.stack-exhausted`, which names the cause, rather than as a failed
invocation.

### Binary floating-point to `decimal` policy

NetWasm selects the newer .NET 11-style conversion for `float`/`double` to
`decimal`: round the **exact binary input value** to the nearest representable
`decimal`, subject to `decimal` precision and range. This applies to casts,
`decimal` constructors, and `Convert.ToDecimal`. It does not mean that every
binary floating-point value is exactly representable as a `decimal`.

This rule is independent of the project's SDK or C# language version. In
particular, a project built with the .NET 10 SDK and C# 14 or earlier does
**not** select the older .NET 10 seven-significant-digit (`float`) or
fifteen-significant-digit (`double`) conversion rule. A desktop `net10.0`
oracle may therefore differ from NetWasm by design for these conversions;
that difference alone is not a compiler bug. It is also recorded in the
[behavior-differences ledger](spec-deviations.md).

The implementation on this source branch passes its focused 16-cell
Debug/Release, wasm32/wasm64, direct/optimized, simulated/linked conversion
matrix against an independent exact-rational oracle. This branch result does
not imply that an already released SDK contains the change. The exception is
limited to these binary-to-`decimal` conversions and does not opt the rest of
CoreLib into .NET 11 semantics.

The candidate [custom attribute query profile](custom-attributes.md) resolves
one closed target and filter during compilation, including user-defined
attributes. Candidate qualification passes; release delivery is pending. It does not enable general runtime
reflection or unfiltered metadata enumeration.

The following are intentionally outside the profile: broad reflection and
reflection-driven code generation, dynamic binding, runtime assembly loading,
runtime-created generic types, managed threads/workers/shared heaps, a managed
thread pool, blocking waits, and implicit browser capabilities. APIs that
require the single-reactor runtime to provide threads may throw
`PlatformNotSupportedException`; source compatibility alone is not runtime
support. Culture/ICU and timezone data are explicit optional capabilities, not
implicit CoreLib contents. Text comparison follows .NET's invariant
globalization mode, which NetWasm always runs: overloads that would select the
current culture, and an explicit culture-sensitive `StringComparison` or
`CompareOptions`, compare ordinally (ignoring case with invariant casing for
the `IgnoreCase` forms), whether `string`, a span, `char`, `Rune` or
`StringComparer` takes it. This is what desktop .NET does with
`DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1`; linguistic collation is not
available.

Abstract and in-memory streams do not imply a general filesystem:
`System.IO.File`, `FileStream`, `Directory`, enumeration/mutation/watching and
arbitrary preopen access are not implemented. The runtime's fixed read-only
`/netwasm-sidecars/` mount, from which a program reads its time zone data and
symbols, is deployment plumbing, not a public file API. Selected
WASI HTTP does not expose `System.Net.Sockets`, raw TCP/UDP, listeners or
general DNS APIs. Selected CLI environment, arguments, output and exit plumbing
does not expose `System.Diagnostics.Process`, subprocess creation, shell
execution or process enumeration. The checked-in upstream WIT closure and host
provider catalog are not a .NET API inventory; see the
[WASI-backed .NET surface](support-status.md#wasi-backed-net-surface).

`NetWasm.Runtime` owns native allocation, exact-GC integration, roots, managed
exceptions, finalization, metadata, and target-specific memory support. Raw
JavaScript owns JavaScript objects/subscriptions; a Component host owns its
declared WIT/WASI imports. Runtime ABI imports are implementation mechanics,
not public Component services. Do not exchange raw pointers or assume wasm32
addresses when targeting wasm64.

Compact is the default precise, non-moving garbage collector;
NetWasmGC and Bump are also selectable at build time. See
[Choosing a garbage collector](runtime-garbage-collection.md) for the tradeoffs
and application project setting. Class libraries remain collector-neutral.

The packaged native runtime is relocatable and linked per application. The
application's static-data end determines the aligned runtime base, and the
linked runtime footprint determines the heap base. The current policy uses a
fixed 64 KiB native stack, a 64 KiB default initial heap, and 64 KiB
linear-memory pages. The runtime manifest validates 4-byte wasm32 and 8-byte
wasm64 pointers and selects the matching link machine; the default and largest
maximum memory is 65,535 pages (4 GiB less 64 KiB) for wasm32 and 16 GiB for wasm64.
These are limits, not pre-reserved runtime tiers.

## Static native interop

The bounded static C implementation is qualified across ordinary application, library and test consumers on wasm32
and raw wasm64. See the [two-way tutorial](static-native-interop.md)
and [support inventory](support-status.md).

Use ordinary source-generated `LibraryImport` or supported raw `DllImport`
declarations on non-generic static methods in non-generic declaring types. The
SDK links regular Wasm `.a` archives into the application, not dynamically loaded
libraries. Logical names need no `.a` suffix and match an explicit target-specific
provider ordinally. Set `<AllowUnsafeBlocks>true</AllowUnsafeBlocks>` for
the stock `LibraryImport` source generator:

```xml
<PropertyGroup>
  <AllowUnsafeBlocks>true</AllowUnsafeBlocks>
</PropertyGroup>

<ItemGroup>
  <NativeLibrary Include="native/wasm32/libexample.a"
                 NetWasmLibraryName="example"
                 WasmTarget="wasm32" />
</ItemGroup>
```

All three fields are required. Source project references propagate declarations;
NuGet library authors package assets with ordinary package-relative
`buildTransitive` declarations. The final application selects its width and
host. Library assets do not grant permissions or select a host. Identical
contributions may coalesce; conflicting reached providers fail. Logical names
do not isolate the native symbol namespace.

| Supported call shape | Boundary |
| --- | --- |
| `sbyte`/`byte`, `short`/`ushort`, `int`/`uint`, `long`/`ulong`, `float`/`double` | Raw C scalar parameters/results; `void` results are supported |
| `nint`/`nuint`, unmanaged data pointers | Guest width, 32 or 64 bits; not interchangeable with fixed-width handles |
| Scalar `ref`/`out` | Call-scoped address; native code must not retain managed storage |
| By-value structs and unions | Unmanaged sequential/explicit layouts, including nested values, packed narrow fields, fixed buffers, explicit padding and qualified empty root values |
| Counted arrays | Qualified byte, integer and aggregate-element input, output and in-out arrays with explicit count/capacity; storage is caller-owned and call-scoped |
| UTF-8 strings | Stock source-generated input marshalling, including null, empty, non-ASCII and embedded-NUL behavior; native code must not retain the buffer |
| `SafeHandle` inputs | Borrowed for the call with lifetime protection; ownership, repeated/reentrant disposal and finalization preserve exact release behavior |
| Raw `DllImport` handles and arrays | Desktop .NET's runtime marshalling: `SafeHandle` and `CriticalHandle` arguments, results, `out` and `ref` parameters, `HandleRef` arguments, and pinned arrays of blittable elements |
| Static callbacks | Address-taken or named `UnmanagedCallersOnly` methods with the supported scalar/pointer signatures, any supported calling convention, explicit registration lifetime and `nint` user tokens |
| Unmanaged function pointers | Calls through `delegate* unmanaged`, with any supported calling convention, to native functions or `UnmanagedCallersOnly` methods, with the argument and result shapes a raw `DllImport` supports |

The supported calling conventions are those .NET accepts on its 64-bit
platforms, each the C ABI as it is there: the default (`Winapi` on an import), `Cdecl`,
`Stdcall` and `Thiscall`, with `SuppressGCTransition` or `MemberFunction`,
named by an import's `CallingConvention` or `[UnmanagedCallConv]`, an
`UnmanagedCallersOnly` method's `CallConvs` or a function pointer's type. An
import marked `[SuppressGCTransition]` behaves as without it. Import flags carry
no additional semantics.

Stock generated code is ordinary CIL, not a compiler-specific generator path;
generation does not make an unsupported raw leaf or helper available.

The aggregate profile does not introduce a raised-alignment attribute:
`StructLayout.Pack` can lower alignment but cannot express an over-aligned C
type. Embedded empty aggregates are rejected; a qualified empty root value uses
the documented logical-to-physical adaptation. Only defined fields and bits are
portable across a union boundary. Native-owned arrays and retained array/string
pointers are outside the profile.

A raw `DllImport` without `[DisableRuntimeMarshalling]` gets desktop .NET's
runtime marshalling for handles and arrays. The compiler gives it a stub, as
desktop .NET's IL stub, that calls the native function with the handle value or
the array's address:

- A `SafeHandle` argument is borrowed for the call. A null handle throws
  `ArgumentNullException` and a closed one `ObjectDisposedException`, before
  native code runs; the handle is released after the call, also when a later
  argument fails.
- A `SafeHandle` or `CriticalHandle` result, `out` or `ref` parameter is made
  through the handle type's parameterless constructor, of any accessibility,
  before the call. A `ref` handle is replaced only when native code changes its
  value. The handle type must not be abstract.
- A `CriticalHandle` argument passes its handle and is kept alive for the call;
  a `HandleRef` passes its handle and keeps its wrapper alive.
- An array of blittable elements is pinned: null passes a null pointer, an empty
  array an address, and native writes are visible whatever `[In]` and `[Out]`
  say. Arrays that need their elements converted (`bool`, `char`, elements
  holding references) and multidimensional arrays are rejected.

Strings, delegates and other classes that runtime marshalling would convert are
rejected where a program reaches them.

Callback signatures remain scalar/pointer only. Callback aggregates, arrays,
byrefs, SafeHandle values and callback-valued parameters/results are rejected.
The `Fastcall` convention, which .NET rejects everywhere, and `Swift`, which it
supports only on Apple platforms, fail with NW1012. Delegate-to-native-pointer
conversion, dynamic
trampolines, worker-thread callbacks and constructor-time managed entry remain
unsupported. A named callback requires normal managed application startup
before native entry.

Broad runtime marshalling (the HRESULT translation of `PreserveSig = false`
among it), raw string leaves, bool and char outside an assembly with
`[DisableRuntimeMarshalling]`, byref returns, varargs, custom marshallers and
`SetLastError` remain outside the profile. Under `[DisableRuntimeMarshalling]`
bool is C's one-byte `bool`, char is `char16_t`, `[MarshalAs]` has no effect
and scalar `ref`/`out` is rejected, as on desktop .NET. Dynamic libraries, thin archives and direct consumer `.o` inputs are rejected. Object
and compatible LTO archive members must match guest width and the qualified
Wasm feature set. Native threads, direct C++ ABI and native C++ exceptions
crossing managed frames remain outside the profile.

Reached calls select exact providers and entry symbols. Unreached declarations
do not retain their archives or enable native linking. Consumer archives are not
linked whole-archive. Archive bytes participate in materialization identity:
changing bytes at the same path invalidates the link, not reusable CIL frontend
facts. Native linked data, stack and heap bounds determine the memory plan and
are validated again on cache hits.

Native code shares guest linear memory but its storage is not automatically a
GC root. Outward calls conservatively preserve managed roots. Callers must
manage pointer lifetimes, and native initialization must not reenter managed
code. Linked dependencies must fit the application's declared host capabilities,
with no Preview 1 fallback or implicit browser/desktop service. wasm64 uses its
explicit raw module path while Memory64 Component packaging remains blocked.

Normal SDK consumers restore packaged build tools and prebuilt archives. They
do not need emsdk, Python or manual link commands. Internal build-tool execution
has no WASI requirement and is independent of the application's ABI.

## Source and license boundary

The compiler, CLI, Component Model tooling, linker, optimizer, and the other
tools that create a user's deployable package are covered by the NetWasm
Community License 1.0. `NetWasm.CoreLib`, `NetWasm.Runtime`, the JavaScript
host, and adjacent framework ports are MIT, with preserved upstream notices
where applicable. See the [licensing
guide](licensing.md).
