# Language, CLI, and .NET behavior differences

NetWasm targets a deliberately bounded, closed-world .NET profile. It does not
claim complete desktop .NET, C# implementation, or ECMA-335 implementation
coverage. This page records behavior that is intentionally different, or for
which the applicable specification permits more than one result.

An implementation gap or known compiler defect is not an accepted deviation.
Those remain work to be fixed or are reported in the
[support-status inventory](support-status.md). The focused tests named below
make accepted differences visible and prevent them from silently expanding.

## How NetWasm reads the specifications

NetWasm implements what the C# specification, ECMA-335 (with Microsoft's
[ECMA-335 augments](https://github.com/dotnet/runtime/blob/main/docs/design/specs/Ecma-335-Augments.md)),
and Microsoft's .NET API reference and guides specify. Where they leave a
result unspecified, undefined, or to the runtime, NetWasm may produce a
different result from desktop .NET, and the compiler optimizes on the
assumption that a program stays inside those contracts. Desktop .NET is the
reference for correctness only inside them: a program outside a documented
contract has no required result, and matching what one desktop runtime happens
to do there is not a goal. NetWasm's own runtime libraries are held to the
same contracts as user code.

## Profile exclusions

The following capabilities are outside the current NetWasm profile because
their runtime and size costs conflict with its closed-world model:

- broad reflection and reflection-driven code generation;
- `dynamic` binding and runtime assembly loading;
- runtime-created generic types;
- managed threads, a managed thread pool, shared heaps, and blocking waits; and
- implicit globalization, filesystem, process, socket, or browser capabilities.

Code that requires an excluded platform capability may fail compilation or
throw `PlatformNotSupportedException`. A supported API shape with an
unsupported expression, operation, or argument instead uses the documented API
exception, normally `NotSupportedException` or an argument exception. See
[current limitations](LIMITATIONS.md) and the
[CoreLib/runtime reference](corelib-runtime.md) for the complete boundary.

## Deliberately selected .NET behavior

| Area | NetWasm behavior | Difference |
| --- | --- | --- |
| Binary floating point to `decimal` | Uses the .NET 11 exact-input conversion policy for casts, constructors, and `Convert.ToDecimal`. | This also applies to projects using the .NET 10 SDK or C# 14 and earlier. It intentionally differs from the older .NET 10 seven/fifteen-significant-digit policy. |
| Invalid `MidpointRounding` with NaN or infinity | Validates the rounding mode first, matching .NET 11. | .NET 10 validation precedence was unspecified for these combined invalid inputs. |
| Runtime member handles | Requires the exact, explicit compiler-emitted declaring-type context for bounded two-argument handle resolution. | CoreCLR also accepts a default context when the member handle identifies the closed type, and a derived context for some inherited methods. NetWasm rejects both with `ArgumentException`. |
| Base `Attribute` equality and hashing | Uses NativeAOT-shaped object identity semantics. Derived attributes can still override `Equals` and `GetHashCode`. | CoreCLR's base implementation discovers and compares instance fields through reflection. NetWasm does not retain that reflection surface. |
| Type and assembly names | A name without the type-symbols sidecar reads `type#<id>` (`Name`, `FullName`, `ToString()`, the default `Object.ToString()` and framework messages), and `Namespace` is `null`. With `NetWasmTypeNames=Full`, the default, the names form as .NET forms them; an assembly's name, which does not depend on it, reads its display name; CoreLib's assembly is `NetWasm.CoreLib`. See [type names](support-status.md#type-names). | A program carries no type or assembly names: they ship in a sidecar, and only a program that reads one loads them. |
| Type lists and lookups | `GetInterfaces`, `GetNestedTypes`, `Assembly.GetTypes`, the `Make*` methods and `Type.GetType(string)` see only the types the program uses, list them in type ID order, and match names whole without parsing them; a lookup by name throws `PlatformNotSupportedException` without type names. `GetGenericParameterConstraints` throws `PlatformNotSupportedException`, a generic parameter's `BaseType` ignores a class-type constraint, and `IsFunctionPointer` reads `false`. See [runtime type information](support-status.md#runtime-type-information). | The compiler keeps only the types a program uses, and the type table describes those. |
| `Delegate.DynamicInvoke` through `Delegate` | Works on a value of its own delegate type. On a value typed `Delegate` or `MulticastDelegate` it runs a parameterless `Action` or a parameterless `Func<T>` of a reference type, and throws `PlatformNotSupportedException` for any other delegate. See [runtime type information](support-status.md#runtime-type-information). | A program carries a delegate type's `Invoke` signature and invocation code only for a delegate type it names, so one call through `Delegate` cannot require them for every delegate type. |
| `Expression.Invoke` of a delegate value | Invoking a lambda expression works; invoking a parameter, constant or other non-lambda expression of a delegate type throws `PlatformNotSupportedException`. | The same `Invoke` signature boundary as `DynamicInvoke`. |
| A static constructor that fails | The use that ran it throws the constructor's own exception, and every later use of the type throws the same exception object again. | Desktop .NET throws a `TypeInitializationException` with that exception as its `InnerException`. Code that catches `TypeInitializationException` has to catch the original type, or `Exception`. |
| Execution-stack sufficiency checks | `RuntimeHelpers.EnsureSufficientExecutionStack` does nothing and `TryEnsureSufficientExecutionStack` returns `true`. Recursion that is too deep ends the program instead of throwing `InsufficientExecutionStackException`; a JavaScript host reports a command that ends this way as `host.stack-exhausted`. | WebAssembly code can't see how much of the engine's call stack is left. |
| Culture-sensitive text comparison | Runs .NET's invariant globalization mode: `CurrentCulture`, `InvariantCulture` and culture-sensitive `CompareOptions` compare ordinally, with invariant casing for the `IgnoreCase` forms, so `string.Compare("a", "B", StringComparison.InvariantCulture)` is positive. See [CoreLib and runtime compatibility](corelib-runtime.md). | Desktop .NET's default mode compares linguistically and returns a negative value for that example. NetWasm carries no ICU or culture data, and gives what desktop .NET gives with `DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1`. |
| Static array initialization fallback | Compiler-recognized RVA initialization is supported. An unrecognized runtime call throws `PlatformNotSupportedException`. | NetWasm does not retain desktop reflection over arbitrary field handles. |

Selecting a newer .NET behavior is scoped to the named operation. It does not
opt the rest of CoreLib into an unqualified future runtime profile.

## Specification-permitted differences

These results are not compiler bugs because C#, ECMA-335, or the relevant .NET
API contract does not require the more specific desktop result.

| Area | NetWasm behavior | Specification or boundary |
| --- | --- | --- |
| `ulong` to `float` | May use intermediate precision, so exact desktop result bits are not promised. | C# 10.2.3 and ECMA-335 I.12.1.3. |
| wasm64 `nuint` to `float` | May use intermediate precision, so exact desktop result bits are not promised. | C# 10.2.3 and ECMA-335 I.12.1.3. |
| `MathF.Round` for already-integral large values | Does not promise CoreCLR's adjacent-bit result from its staged-scaling implementation. | The API result, rather than CoreCLR's internal algorithm, is the contract. |
| `Math`/`MathF` `Sin` and `Tan` of negative zero | Exact negative-zero result bits can vary with the target math implementation. | The API does not promise architecture-independent desktop result bits. |
| Finite `Math.Pow` results | Exact result bits can vary with the target math implementation. | The API does not promise architecture-independent desktop result bits. |
| Sign and payload of a NaN result | A NaN the optimizer computes ahead of time is WebAssembly's canonical NaN: positive, quiet, without payload. At run time NaNs propagate as the hardware's do. | WebAssembly leaves a NaN result's sign and payload nondeterministic, and desktop .NET's own NaNs differ by architecture: `0f / 0f` is `0xFFC00000` on x64 and `0x7FC00000` on Arm64. |
| `MultiplyAddEstimate` on `float`, `double` and their vectors | Rounds the product and then the sum, as Mono does. Desktop .NET fuses them into one rounding on hardware with FMA, so the last bit can differ. | The API returns an estimate and does not promise either rounding; desktop results already vary with the processor. |
| `GetHashCode` of a struct that does not override it | Combines all its fields, and calls the `GetHashCode` of each. Desktop .NET takes the first field that is not a null reference, so a later field whose `GetHashCode` throws shows only here. | The API promises no more than equal hash codes for equal values. |
| Directly emitted invalid open-instance delegates | NetWasm need not accept the malformed construction. | The emitted CIL violates ECMA-335 II.14.6 and III.4.21 preconditions; CoreCLR acceptance is not required behavior. |
| CLI rank-one `T[*]` to `T[]` | Does not promise CoreCLR's zero-bound identity normalization or its derived mutable-address exception. | C# cannot express `T[*]`, and ECMA-335 does not require CoreCLR's normalization. |

## Unsafe code outside its documented contract

`System.Runtime.CompilerServices.Unsafe`, unmanaged pointers and
`MemoryMarshal` let a program step outside type safety. Their documentation
says which uses are defined. The rest have undefined behavior, and NetWasm
gives no result for them that a program may rely on.

### Object layout

ECMA-335 and the API reference define the layout of:

- structs without references that have sequential or explicit layout (C#
  gives structs sequential layout by default);
- array elements, stored contiguously, and the elements of an
  `[InlineArray]` struct, whose "storage is sequentially replicated"
  `Length` times;
- explicit field offsets, which ECMA-335 II.10.7 measures "from the beginning
  of the instance of the type", meaning "the start of the set of members
  explicitly defined in type t, excluding all members defined in any types from
  which type t directly or indirectly inherits"; and
- alignment: "Built-in data types shall be properly aligned" (ECMA-335
  I.12.6.2).

They leave the rest to the runtime:

- A class's layout. ECMA-335 I.9.5: "autolayout: A class marked autolayout
  indicates that the loader is free to lay out the class in any way it sees
  fit; any layout information that might have been specified is ignored. This
  is the default."
- The managed layout of a class or struct that holds a reference, even one
  marked sequential. The `StructLayoutAttribute` remarks: "The common language
  runtime controls the physical layout of the data fields of a class or
  structure in managed memory." Sequential layout, "for non-blittable types,
  ... controls the layout when the class or structure is marshaled to unmanaged
  code, but does not control the layout in managed memory."
- The object header. ECMA-335 defines none, and runtimes differ: a Mono object
  begins with a vtable pointer and a synchronization pointer, a CoreCLR object
  with one method table pointer.

So two classes with the same fields need not share a layout, and the offset of
a class's first field is not fixed. NetWasm currently places a class's fields in
declaration order after a fixed-size header. Programs must not rely on either:
NetWasm may change both, for example to a header whose size depends on the
type, while keeping every field properly aligned. The APIs that report layout
stay consistent with it: `RuntimeHelpers.OffsetToStringData` is the same for
every string, and `MemoryMarshal.GetArrayDataReference` returns each array's
first element. The
[Unsafe code best practices](https://learn.microsoft.com/dotnet/standard/unsafe-code/best-practices)
guide says the same for programs: "DON'T make assumptions about the sizes and
offsets of anything other than primitives and structs with sequential or
explicit layout."

### Re-typing a reference

The `Unsafe.As<T>(object)` remarks: "The behavior of `Unsafe.As<T>(o)` is only
well-defined if the typical "safe" casting operation `(T)o` would have
succeeded. Use of this API to circumvent casts that would otherwise have failed
is unsupported and could result in runtime instability." The same remarks say
the API suppresses the runtime's type checks: "No `InvalidCastException` will
be thrown."

The `Unsafe.As<TFrom, TTo>(ref TFrom)` remarks: "It is the caller's
responsibility to ensure that the cast is legal. No runtime check will be
performed."

The Unsafe code best practices guide: "DON'T cast structs to classes or vice
versa" and "DON'T use `Unsafe.As` for struct-to-struct or class-to-class
conversions unless you're absolutely sure that the cast is legal."

NetWasm performs no check either, and its whole-program analysis trusts the
type the code declares: the result of a re-typing is taken to be what the code
says it is. A program that re-types a reference as a class its object is not an
instance of, a delegate as a delegate type with another signature, or a struct
that holds references as another struct type has undefined behavior. On
NetWasm, a call through such a reference may run the method of the type the
code declared, or the process may stop with a diagnostic at a call whose
analysis ruled out the object's actual type. NetWasm does not throw
`InvalidCastException` for it.

### References as data, and offsets between fields

- A reference copied as bytes, as an integer or through an unmanaged pointer.
  The Unsafe code best practices guide: "DON'T use unmanaged pointers to store
  GC references into heap locations (omitting the Write Barrier)" and "DON'T
  use non-atomic operations on GC references."
- An address offset from one field of a class, or of a struct that holds
  references, to another. That layout is the runtime's (see above), and
  ECMA-335 III.1.1.5 leaves the garbage collector's behavior unspecified for a
  managed pointer that "refers to any other location (an object header or a
  gap in the allocated memory)" than a field, an array element, or the end of
  an array.

Both have undefined behavior. NetWasm's analysis does not promise to follow
such a value to where desktop .NET would find it.

### How these cases are tested

Cases inside the contracts compare their results with desktop .NET. The
aliasing matrix (`AliasingMatrixTests`) and the field-flow corpus
(`FieldFlowSoundnessCorpusTests`) list the cases outside them in each class's
`OutsideTheContract` set, citing the documentation each falls outside. Each of
those compiles and validates at every optimization level, and no test asserts
what it returns.

## External ABI observability

A host boundary can expose less information than an in-process managed call. A
WIT function whose result type is only an integer cannot transport an arbitrary
managed exception object or preserve desktop exception-type identity. In that
case the Component adapter reports operation failure according to the declared
WIT contract. This is an ABI boundary, not permission for managed code inside a
NetWasm module to lose exception identity.

## Qualification policy

Accepted differences have paired skipped theories or explicit assertions in
`KnownNonBugCorpusPartitioner.cs`. Each skip carries its reason and, where
applicable, its C# or ECMA-335 reference. Additions require all of the following
in the same change:

1. evidence that the behavior is outside the selected profile or permitted by
   the governing contract;
2. a narrowly scoped test and skip reason;
3. a user-visible entry on this page; and
4. confirmation that the case is not masking a compiler or CoreLib defect.

This ledger is intentionally conservative. If the specification requires a
result, implementation cost or WebAssembly instruction availability does not
turn a mismatch into an accepted deviation.
