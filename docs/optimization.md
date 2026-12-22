# Optimization reference

`NetWasmOptimization` picks a level, and each level is a set of individual
optimizations. A project can turn any one of them on or off without changing
the level, to trade speed against size or to rule one out while looking into a
problem.

## Levels

| Level | Use it for | Default |
| --- | --- | --- |
| `None`, `O0` | Fast builds while you edit; no optimization | `O0` in Debug |
| `O1`, `O2`, `O3` | Speed; `O3` gives the fastest code | |
| `Os`, `Oz` | Small code that still inlines calls inside loops | `Oz` outside Debug |

Two tools optimize a program, and the level sets both:

- The **NetWasm compiler** does one of three things: nothing at `None` and
  `O0`, its speed optimizations at `O1`, `O2` and `O3`, and its size
  optimizations at `Os` and `Oz`. The levels of one row above give the same
  compiler output, so a result measured or tested at one of them holds for the
  compiler's part at the others.
- Binaryen's **`wasm-opt`** then runs over the linked module at the level you
  picked, from `-O1` to `-Oz`. That is all that differs between `O1`, `O2` and
  `O3`, and between `Os` and `Oz`: `O1` runs its fewest passes, and `O3` and
  `Oz` its most.

```xml
<PropertyGroup>
  <NetWasmOptimization>O3</NetWasmOptimization>
</PropertyGroup>
```

`None` and `O0` do not run `wasm-opt`. Three settings change what it does at
the other levels:
`NetWasmOptimizerConverge=true` repeats the passes until the module stops
shrinking, `NetWasmOptimizerLowMemoryUnused=true` lets Binaryen fold constant
address offsets into loads and stores, and
`NetWasmOptimizerMergeSimilarFunctions=true` merges functions that differ only
in constants and the functions they call. All three are off by default; see
the [configuration reference](configuration.md#optimization).

## Individual optimizations

Each property below takes `Auto` (the default: the level decides), `Enabled`
or `Disabled`. `Enabled` applies the optimization even at a level that leaves
it off, `Disabled` leaves it out at every level. A few take another value too,
listed after the table.

```xml
<PropertyGroup>
  <NetWasmOptimization>Oz</NetWasmOptimization>
  <NetWasmManagedLoopVectorization>Enabled</NetWasmManagedLoopVectorization>
</PropertyGroup>
```

| Property | What it does | On at |
| --- | --- | --- |
| `NetWasmManagedAddressTakenValuePromotion` | Keeps a value-type local whose address is taken in Wasm locals when the address does not escape, structs with reference fields included. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedAllocationElimination` | Removes allocations, and computed values, that nothing reads. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedAllocationScalarReplacement` | Replaces an object that never escapes its method with a local per field. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedArrayBoundsCheckElimination` | Leaves out array bounds checks a loop's range proves unnecessary. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedArrayLoopIdioms` | Turns loops that fill or copy arrays into bulk memory operations. | `O1`, `O2`, `O3` |
| `NetWasmManagedArrayStoreCheckElimination` | Skips the covariant array store check where the element type is exact. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedBranchPrefixDuplication` | Duplicates a short code prefix into each branch that jumps to it; size-limited at `Os` and `Oz`. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedByRefNullCheckElimination` | Leaves out the null check of a reference (`ref`) the compiler proves non-null: the address of a local, argument, static, array element or field, or one already used. A span loop is versioned: a test before it runs a copy without checks when none of the elements it reads is at address 0, and the loop as written otherwise. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedConditionalSelects` | Turns a branch whose arms only compute a number into a `select`. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedConditionalStoreMerging` | Stores once to a field that both arms of an `if` store to. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedConstantArgumentPropagation` | Specializes a method for constant arguments every caller passes. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedConstantCallFolding` | Folds string and UTF-8 comparisons of constants at compile time. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedConstantMathFolding` | Computes `MathF.Sin`, `MathF.Cos` and `MathF.Tan` of a constant while compiling, bit for bit as the runtime's C library computes them, for any constant below 2^28·π/2 (about 4.2e8) in magnitude. A rotation of a constant (`Matrix4x4.CreateRotationX`, `Quaternion` and the others) folds too where `MathF.SinCos` is inlined into it. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedDeadLoopDeletion` | Removes a loop that always finishes and whose work nothing reads: one that cannot throw, writes only its method's locals, calls only methods without effects, and leaves no value used after it. A loop that might run forever, throw or start a type's static constructor stays. A loop that ends only once its counter wraps around, as `for (long i = 0; i != n; i++) { }` does for a negative `n`, ends in a known number of iterations and goes, as it does under LLVM's loop deletion; see [When levels behave differently](#when-levels-behave-differently). | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedDeadValueElimination` | Removes a value nothing reads, and a store to a local that no later code reads, when computing the value cannot throw or have another effect: arithmetic that cannot overflow or divide by zero, pure `Math` calls, and reads of locals, arguments and constants. A division that may throw, checked arithmetic, an array element or field read, a static field read (which may run a static constructor) and a call with effects stay; such a call's unread result is dropped. A call whose result nothing reads goes when its method only computes and returns: it cannot throw, writes only its own locals, starts no static constructor, has no `try` block, holds no lock, ends every loop it runs and calls only such methods. Such a method counts only when it is static and takes only numbers, `NoInlining` or not: a call that passes `this`, an object, a reference or a struct stays, as desktop .NET keeps such an argument alive until the call. A method with a `try` block is left as written. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedDevirtualization` | Calls the implementation directly when the object's exact type is known. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedDispatcherElimination` | Structures reducible control flow without a dispatch loop. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedEmptyFinallyRemoval` | Removes `finally` handlers left with nothing to run. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedFieldLoadReuse` | Reuses a field's value read earlier when nothing can have changed it. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedIdempotentLoopCollapse` | Runs a counted loop whose iterations all repeat the first one once. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedInlineArrayData` | Addresses one-dimensional array elements from the array itself instead of through its data pointer. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedIntegerCheckElimination` | Leaves out overflow and divide-by-zero checks the operands' ranges rule out. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedKnownArgumentSpecialization` | Calls a copy of a method made for a value its caller passes: an object of a known class, `null`, a delegate over a known method, or a constant the method tests or switches on (a `StringComparison`, an enum). In the copy, calls through the value are direct and tests of it fold; a `Comparison<T>` lambda passed to `Sort` reaches the comparisons as a direct call. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedLoopInvariantExpressionHoisting` | Moves an expression that does not change inside a loop to before the loop. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedLoopInvariantFieldHoisting` | Reads a field a loop never writes once, before the loop; `NullChecks` also moves its null check. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedLoopRotation` | Tests a loop's condition at its end, with one test before entry. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedLoopStoreForwarding` | Keeps an array element a loop updates in place in a local until the loop ends. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedLoopStrengthReduction` | Steps an address through a loop instead of recomputing it from the counter. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedLoopUnrolling` | Unrolls small loops with a known trip count. | `O1`, `O2`, `O3` |
| `NetWasmManagedLoopVectorization` | Runs element-wise array loops, and sums, minimums and maximums, with 128-bit SIMD. | `O1`, `O2`, `O3` |
| `NetWasmManagedMethodInlining` | Inlines managed methods: whatever pays for speed at `O1`, `O2` and `O3`; `AggressiveInlining` ones, very small ones and calls in loops at `Os` and `Oz` (`Loops`). | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedMulticastInlineDispatch` | Calls a single-cast delegate directly instead of through the multicast loop. | `O1`, `O2`, `O3` |
| `NetWasmManagedNewObjectNullCheckElimination` | Leaves out null checks on objects `new` just created. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedPureCallReuse` | Reuses the result of a pure `Math` call repeated with the same arguments. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedQuotientReuse` | Computes a remainder from the quotient of the same division. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedRangeBranchFolding` | Removes a branch whose outcome the operands' ranges decide. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedScalarCallPreservation` | Plans how long numeric values in a method stay live across calls, so the engine spills fewer registers around them. | `O1`, `O2`, `O3` |
| `NetWasmManagedStaticArrayPopulationElimination` | Builds a static array of constant elements as data instead of running the code that fills it. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedStaticDataViewElimination` | Reads a `ReadOnlySpan<T>` over constant data directly, without building the span. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedStaticPreinitialization` | Starts a type whose static constructor only stores constants in its own static fields (numbers, `bool`, `char`, enums, `null` and string literals) with those values in the static data, as Native AOT preinitializes it: the constructor never runs and nothing checks that it ran. A generic type, a field with data of its own, a native-sized integer and a constructor that does anything else keep the constructor and its checks. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedStructScalarReplacement` | Splits a struct local used field by field into a local per field. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedSwitchBitTests` | Tests a bit mask for a `switch` with one or two targets. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedTailRecursionElimination` | Turns a static method's call of itself just before it returns into a branch back to its start, so recursion of that form needs no stack. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedUnwrittenStaticFieldFolding` | Reads a static field no code writes as its default value. | Every level |

`None` and `O0` turn every one of them off except
`NetWasmManagedUnwrittenStaticFieldFolding`, which runs at every level so that
every level reaches the same host imports.

Other values:

- `NetWasmManagedMethodInlining`: `Loops` inlines `AggressiveInlining`
  methods and calls inside loops, as `Os` and `Oz` do; `Enabled` inlines
  whatever pays for speed, as `O1`, `O2` and `O3` do.
- `NetWasmManagedLoopInvariantFieldHoisting`: `NullChecks` also moves the
  field's null check before the loop, as every optimizing level does; `Enabled`
  is a narrower form that leaves the check in the loop.
- `NetWasmManagedAddressTakenValuePromotion`: `References` also promotes
  structs with reference and byref fields, as every optimizing level does;
  `Enabled` promotes only structs without them.

`NetWasmManagedInliningHints` decides how `AggressiveInlining` is treated:
`Auto` follows the level, `Preserve` always honors it, `IgnoreAggressive` never
does.

## When levels behave differently

A correct program computes the same result at every level, with four kinds of
exception. Where desktop .NET's own Debug and Release builds behave
differently, `O0` behaves as a Debug build does and `O1` and above as an
optimized Release build does. Code that an API documents as undefined may
give different results at different levels. And a loop whose work nothing
reads is removed at `O1` and above even when it would end only after its
counter wraps around, so a program that takes 2^32 or 2^64 iterations to get
past it at `O0` and on desktop .NET gets past it at once. A call to a `NoInlining`
method that only computes, whose result nothing reads, is removed at `O1` and above, as Mono AOT's LLVM
removes it, where desktop .NET makes the call; code that times such a call measures nothing.
Each case is listed here with the
tests that hold it in place; anything else that differs between levels is a
bug.

| Case | `O0` | `O1` and above | Desktop .NET | Tests |
| --- | --- | --- | --- | --- |
| Frames of inlined methods. An inlined method runs in its caller's frame, so a stack trace leaves it out, and the depth at which the stack runs out changes. | Only `AggressiveInlining` methods are inlined | The optimizer also inlines other methods | Debug inlines only `AggressiveInlining` methods; Release inlines others too | `StackTraceCompilationTests.AnInlinedMethodHasNoFrameOfItsOwn` |
| A loop whose work nothing reads that ends only once its counter wraps around, such as `for (long i = 0; i != n; i++) { }` with a negative `n` | Runs every iteration | Removed, as LLVM's loop deletion removes it | Runs every iteration | `DeadLoopEliminatorTests.DeadLoopGoes` ("counter that wraps to its bound") |
| Tail calls of a method to itself. A static method that returns what a call of itself returns, such as `Sum(n - 1, total + n)`, runs as a loop, so the depth at which the stack runs out changes. Some keep their calls at every level: a `NoInlining` method, one with an exception handler or a `fixed` or `stackalloc` local, one whose compiled code can read a local before writing it (each call starts its locals at zero, a loop would not), and one that passes the address of one of its own arguments or locals to a call, such as an `out` or `ref` argument, a struct local whose instance method it calls, or the span over a local that `string + char` makes. | Each call has a frame of its own, and deep recursion runs out of stack | The call becomes a branch back to the method's start, so the recursion runs in one frame | A Debug build keeps every call; optimized Release code loops once tiered compilation has optimized the method, and also keeps the calls of a `NoInlining` method and of one that passes such an address | `SelfTailCallCompilationTests` |
| A call to a `NoInlining` static method that takes only numbers and only computes and returns, whose result nothing reads | Called | Removed, as LLVM removes it for Mono AOT | Called: the JIT neither inlines nor removes a `NoInlining` call | `LiveInstructionMarkerTests.MarksWhatStays` ("call to an effect-free method only a removed sum reads"), `EffectFreeCallCorpusTests` |
| [Unsafe code outside its documented contract](spec-deviations.md#unsafe-code-outside-its-documented-contract) | Undefined | Undefined, and may differ from `O0` | Undefined, by the API's documentation | `AliasingMatrixTests`, `FieldFlowSoundnessCorpusTests` |

## Checking a result

An optimization is never meant to change what a correct program computes. If a
program behaves differently at one level than at `O0` in a way the table above
does not list, disabling optimizations one at a time finds the one involved;
please
[report it](https://github.com/zion-sati/NetWasm/issues) with the property
that changes the result.

For measured speed and size at each level, see
[performance](performance.md) and [size measurements](size-and-methodology.md).
