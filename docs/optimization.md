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

At every level, a program uses the LINQ iterators desktop .NET uses by default,
and at every level but `None` and `O0` the compiler turns many queries into
[loops](#linq-queries-as-loops-preview). Set `UseSizeOptimizedLinq` to `true` for
LINQ's smaller, slower iterators, which are never turned into loops and read a
query's source at other times in some cases.

```xml
<PropertyGroup>
  <NetWasmOptimization>O3</NetWasmOptimization>
</PropertyGroup>
```

`None` and `O0` do not run `wasm-opt`. Two settings change what it does at
the other levels:
`NetWasmOptimizerConverge=true` repeats the passes until the module stops
shrinking, and `NetWasmOptimizerLowMemoryUnused=true` lets Binaryen fold constant
address offsets into loads and stores. Both are off by default; see
the [configuration reference](configuration.md#optimization). A third,
`NetWasmOptimizerMergeSimilarFunctions`, decides whether
[similar functions](#similar-functions) share one body.

A program built at `None` or `O0` can import a few host functions that the
same program does not import at the other levels, because they are on a path
only the optimizers can show it never takes. It does not call them. The ones
we know of are:

| A program that uses | May also import at `None` and `O0` |
| --- | --- |
| `System.Text.Json`, text formatting | Random numbers (`wasi:random/random`) |
| Compiled expression trees | The monotonic clock (`wasi:clocks/monotonic-clock`) |
| `System.Xml` | Writing, resizing and flushing files (`wasi:filesystem/types`) |

It matters only for a host that does not provide one of them: such a host
refuses the `O0` build and runs the others.

## LINQ queries as loops (preview)

At every level but `None` and `O0`, a query over an array or a `List<T>` that a
method makes and uses up itself runs as a loop in that method, without
allocating the query's iterators, such as a `foreach` over `orders.Where(...)`
and `orders.Where(...).Select(...).Sum()`. So does a `foreach` over a method of
your own with `yield return`, and a query over a `HashSet<T>`, a
`Dictionary<TKey, TValue>` or its `Values`, where the method that makes the query
knows which of them it is. At `O1` to `O3`, a method that takes a lambda, such as
`Sum` or `Max`, called on a `List<T>` or one of these three itself is a loop too. The
lambdas may capture variables, also where the query is itself inside a loop. A query
the compiler leaves alone runs LINQ's ordinary code and gives the same result.

This is a preview feature: more queries become loops in later releases. These do
not yet, or only in part:

| Query | Levels | What happens |
| --- | --- | --- |
| `Take` after another operator, and `TakeWhile` | `Os`, `Oz` | Allocates its iterators and calls them for each element |
| `Skip` after `Where` over an array | `Os`, `Oz` | The same |
| `Skip` and `Take` on a `HashSet<T>` or a dictionary | All | The same |
| `Zip` and `Concat` | `Os`, `Oz` | The same |
| `Where` with a lambda that also takes the index, over a `List<T>` | `Os`, `Oz` | The same |
| `Where` with a lambda that also takes the index, over a `List<T>`, and then `Select` or `ToArray` | All | Allocates the list's enumerator and calls it for each element |
| A `foreach` over a `List<T>`, a `HashSet<T>` or a `Queue<T>` that the method converts to `IEnumerable<T>` | `Os`, `Oz` | The same with the collection's enumerator, unless the method makes the list itself |
| Several loops in one method over collections it is given and converts to `IEnumerable<T>`, or several `Where` with the index over lists | `O1` to `O3` | One of them runs without its enumerator, one inside another loop before the others; the rest allocate theirs and call it for each element, with the same results |
| A `foreach` over a dictionary's `Values` converted to `IEnumerable<T>` | All | The same |
| `Sum`, `Max` or `Min` with a lambda, called on an array itself | All | Allocates an enumerator and calls it for each element |
| The same, called on a collection itself | `Os`, `Oz` | The same |
| A longer iterator method, one that would add more than about 100 IL instructions to the method that uses it, as one with two `using` blocks or a `foreach` over a `List<T>` inside another does | `Os`, `Oz` | Allocates its iterator and calls it for each element |
| An iterator method that enters a `using`, a `lock` or a `try` for each element, or has a `yield return` in each of two of them, one after the other | All | Runs without its iterator, but still goes through the iterator's states for each element, with up to 1.6 times the instructions of desktop .NET |

## Similar functions

NetWasm compiles generic code separately for each type, so a program can hold
many functions that do the same and differ only in constants, such as a type's
size, and in the functions they call. At `Os` and `Oz` they share one body: each
copy becomes a short function that passes its constants to the shared body, and
the shared body calls a copy's own functions through the module's function table.

Functions are merged when there are at least four copies and the module gets at
least 1,024 bytes smaller. Below that, merging makes the module a little smaller
but its compressed download larger. A program in which nothing qualifies, as in
most small ones, is the same module with and without the setting.

A copy keeps its own body when it has a loop that does little but call a short
function of its own, such as a benchmark of `Math.Sin`: the call through the
table would be more than a tenth of each turn.

The uncompressed module is always smaller. Its compressed download is smaller or
nearly the same: with Brotli, 0.4% to 10% smaller for programs with many copies,
and 0.2% to 0.3% larger for DoomSharp and an app that uses `HttpClient`.

A merged program does a little more work, because each call of a merged function
makes a second call and the shared body calls through a table. In Wasmtime, a
program that sorts, groups and looks up objects of eight classes runs 4% more
instructions, and one that writes and reads JSON 1% more. Their times on an
Apple M1 and an Intel Kaby Lake, in Wasmtime and in Node.js, were from 14% shorter
to 2% longer. DoomSharp renders its frames 3% to 4% faster in Chromium.

`NetWasmOptimizerMergeSimilarFunctions=false` keeps every copy, for a program
whose time goes into such code. `true` merges at `O1` to `O3` too, by the same
rule. See [many types in a JSON context](size-and-methodology.md#many-types-in-a-json-context)
for what it saves.

The module needs no WebAssembly feature it did not need before. A merged
function is one more frame in an engine's own backtrace, for example Wasmtime's
after a trap: the shared body, then the copy that called it. Release modules
have no function names, so both show as numbers. A C# stack trace names the same
methods as without merging. A build with `NetWasmDebugInfo` is not merged, so a
debugger steps through each method's own code.

## Relaxed SIMD

.NET documents a few vector operations as giving whatever the hardware gives
in some cases. WebAssembly's fixed-width SIMD gives one result on every engine,
which can cost several machine instructions where the CPU has one. Relaxed SIMD
instructions let the engine use that one.

```xml
<PropertyGroup>
  <NetWasmRelaxedSimd>true</NetWasmRelaxedSimd>
</PropertyGroup>
```

With `NetWasmRelaxedSimd` on, these methods of `Vector128` use relaxed
instructions, and so do those of them `Vector` has:

| Method | Instruction | What may differ between engines |
| --- | --- | --- |
| `MultiplyAddEstimate` on `float` and `double` | `relaxed_madd` | Whether the product is rounded before the sum |
| `FusedMultiplyAdd` on `float` and `double`, and `Math` and `MathF`'s | `relaxed_madd` | The same. Without the option it always rounds once, in software |
| `ShuffleNative` | `relaxed_swizzle` | The value read for an index past the last lane |
| `ConvertToInt32Native`, `ConvertToUInt32Native` | `relaxed_trunc` | The result for NaN and for a value the integer type cannot hold |
| `MinNative`, `MaxNative` and `ClampNative` on `float` and `double` | `relaxed_min`, `relaxed_max` | The result for NaN, and for zeros of different sign |

.NET's own code calls some of them, so the option also reaches
`System.Numerics` vectors and matrices, whose results may round differently.
Every operation that promises one result keeps it: `Shuffle`, `Min`, `Max`,
`ConvertToInt32` and ordinary `a * b + c` compile as they do without the option.

### Using the instructions directly

`System.Runtime.Intrinsics.Wasm.RelaxedSimd` has a method for each instruction,
the ones above and those no portable method reaches: the 8-bit dot products, the
negated multiply-add, lane selection and the Q15 multiply. It is .NET 12's class,
with the same methods, so code that uses it needs no change there. .NET 11's own
libraries do not have it: a library that also targets desktop .NET puts these
calls behind an `#if`.

```csharp
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.Wasm;

static int Dot(ReadOnlySpan<sbyte> weights, ReadOnlySpan<byte> inputs)
{
    var total = 0;
    var i = 0;
    if (RelaxedSimd.IsSupported)
    {
        var sum = Vector128<int>.Zero;
        for (; i <= weights.Length - 16; i += 16)
        {
            sum = RelaxedSimd.DotProductAddNative(
                Vector128.Create(weights.Slice(i, 16)),
                Vector128.Create(inputs.Slice(i, 16)),
                sum);
        }
        total = Vector128.Sum(sum);
    }
    for (; i < weights.Length; i++)
    {
        total += weights[i] * inputs[i];
    }
    return total;
}
```

The dot products give the same result on every engine only while each element of
the second vector is at most 127.

`RelaxedSimd.IsSupported` is the option's value, decided when the program is
compiled: without the option the guarded code is not in the program, and an
unguarded call throws `PlatformNotSupportedException`.

### Before you turn it on

The option is off by default, for two reasons:

- **The module needs an engine with relaxed SIMD.** Chrome and Edge have it from
  114, Firefox from 145, Safari from 27.3, Node.js from 21 and Wasmtime from 15,
  by the [WebAssembly feature status](https://webassembly.org/features/) table.
  An engine without it rejects the whole module, not only the methods that use
  it. To serve both, publish the program twice, with and without the option, and
  have the page or host pick one before it loads either; `WebAssembly.validate`
  on a small module with one relaxed instruction tells whether the engine has
  them.
- **Results can depend on the machine.** Compare floating-point results with a
  tolerance. Wasmtime gives the same results on every CPU when it runs with
  `-W relaxed-simd-deterministic=y`.

`nwc` takes the option as `-relaxedsimd+`, for `nwc componentize` too.

## Individual optimizations

Each property below takes `Auto` (the default: the level decides), `Enabled`
or `Disabled`. `Enabled` applies the optimization even at a level that leaves
it off, `Disabled` leaves it out at every level. A few take another value too,
listed after the table.

```xml
<PropertyGroup>
  <NetWasmOptimization>Oz</NetWasmOptimization>
  <NetWasmManagedLoopUnrolling>Enabled</NetWasmManagedLoopUnrolling>
</PropertyGroup>
```

| Property | What it does | On at |
| --- | --- | --- |
| `NetWasmManagedAddressTakenValuePromotion` | Keeps a value-type local whose address is taken in Wasm locals when the address does not escape, structs with reference fields included. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedAllocationElimination` | Removes allocations, and computed values, that nothing reads, and the cached delegate of a lambda that runs in line. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedAllocationScalarReplacement` | Replaces an object that never escapes its method with a local per field. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedArrayBoundsCheckElimination` | Leaves out array bounds checks a loop's range proves unnecessary. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedArrayLoopIdioms` | Turns loops that fill or copy arrays into bulk memory operations. | `O1`, `O2`, `O3` |
| `NetWasmManagedArrayStoreCheckElimination` | Skips the covariant array store check where the element type is exact. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedBranchPrefixDuplication` | Duplicates a short code prefix into each branch that jumps to it; size-limited at `Os` and `Oz`. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedByRefNullCheckElimination` | Leaves out the null check of a reference (`ref`) the compiler proves non-null: the address of a local, argument, static, array element or field, or one already used. A span loop is versioned: a test before it runs a copy without checks when none of the elements it reads is at address 0, and the loop as written otherwise. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedConditionalLoopVectorization` | Runs counted loops with conditions over numbers in arrays and spans with 128-bit SIMD: a search, such as LINQ's `Any`, `First` and `Array.FindIndex`, a count, and a sum of the elements that match. Of several conditions joined by `&&`, each must be one that may as well be tested when an earlier one fails. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedConditionalSelects` | Turns a branch whose arms only compute a number into a `select`, joins conditions that only compute numbers into one branch, and tests a range with constant ends, such as `c >= '0' && c <= '9'`, with one comparison. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedConditionalStoreMerging` | Stores once to a field that both arms of an `if` store to. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedConstantArgumentPropagation` | Specializes a method for constant arguments every caller passes. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedConstantCallFolding` | Folds string and UTF-8 comparisons of constants at compile time, and the length of an array made with a constant one, such as `Array.Empty<T>()`. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedConstantMathFolding` | Computes `MathF.Sin`, `MathF.Cos` and `MathF.Tan` of a constant while compiling, bit for bit as the runtime's C library computes them, for any constant below 2^28·π/2 (about 4.2e8) in magnitude. A rotation of a constant (`Matrix4x4.CreateRotationX`, `Quaternion` and the others) folds too where `MathF.SinCos` is inlined into it. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedDeadLoopDeletion` | Removes a loop that always finishes and whose work nothing reads: one that cannot throw, writes only its method's locals, calls only methods without effects, and leaves no value used after it. A loop that might run forever, throw or start a type's static constructor stays. A loop that ends only once its counter wraps around, as `for (long i = 0; i != n; i++) { }` does for a negative `n`, ends in a known number of iterations and goes, as it does under LLVM's loop deletion; see [When levels behave differently](#when-levels-behave-differently). | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedDeadValueElimination` | Removes a value nothing reads, and a store to a local that no later code reads, when computing the value cannot throw or have another effect: arithmetic that cannot overflow or divide by zero, pure `Math` calls, and reads of locals, arguments and constants. A division that may throw, checked arithmetic, an array element or field read, a static field read (which may run a static constructor) and a call with effects stay; such a call's unread result is dropped. A call whose result nothing reads goes when its method only computes and returns: it cannot throw, writes only its own locals, starts no static constructor, has no `try` block, holds no lock, ends every loop it runs and calls only such methods. Such a method counts only when it is static and takes only numbers, `NoInlining` or not: a call that passes `this`, an object, a reference or a struct stays, as desktop .NET keeps such an argument alive until the call. A method with a `try` block is left as written. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedDevirtualization` | Calls the implementation directly when the object's exact type is known, or that it is an array used through one of its collection interfaces. | `O1`, `O2`, `O3`, `Os`, `Oz` |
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
| `NetWasmManagedLoopStoreForwarding` | Keeps an array element a loop updates in place, or a field of a struct local the loop reads, in a local while the loop runs. With `NetWasmManagedLoopUnrolling` on too, a call few iterations make that changes such fields leaves the loop. The loop that is left has a copy without the null checks one test ahead of it makes needless. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedLoopStrengthReduction` | Steps an address through a loop instead of recomputing it from the counter. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedLoopUnrolling` | Unrolls small loops with a known trip count. | `O1`, `O2`, `O3` |
| `NetWasmManagedLoopVectorization` | Runs element-wise array loops, and sums, minimums and maximums, with 128-bit SIMD. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedMethodInlining` | Inlines managed methods: whatever pays for speed at `O1`, `O2` and `O3`; `AggressiveInlining` ones, very small ones and calls in loops at `Os` and `Oz` (`Loops`). | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedMulticastInlineDispatch` | Calls a single-cast delegate directly instead of through the multicast loop. | `O1`, `O2`, `O3` |
| `NetWasmManagedNewObjectNullCheckElimination` | Leaves out null checks on objects `new` just created. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedPureCallReuse` | Reuses the result of a pure `Math` call repeated with the same arguments. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedQuotientReuse` | Computes a remainder from the quotient of the same division. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedRangeBranchFolding` | Removes a branch whose outcome the operands' ranges decide, and tests the values a `CompareTo` compared instead of its result. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedScalarCallPreservation` | Plans how long numeric values in a method stay live across calls, so the engine spills fewer registers around them: `float`, `double` and `long` values at `O1`, `O2` and `O3`, and only `float` and `double` at `Os` and `Oz`. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedStaticArrayPopulationElimination` | Builds a static array of constant elements as data instead of running the code that fills it. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedStaticDataViewElimination` | Reads a `ReadOnlySpan<T>` over constant data directly, without building the span. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedStaticPreinitialization` | Starts a type whose static constructor only stores constants in its own static fields (numbers, `bool`, `char`, enums, `null` and string literals) with those values in the static data, as Native AOT preinitializes it: the constructor never runs and nothing checks that it ran. A generic type, a field with data of its own, a native-sized integer and a constructor that does anything else keep the constructor and its checks. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedStructScalarReplacement` | Splits a struct local used field by field into a local per field. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedSwitchBitTests` | Tests a bit mask for a `switch` with one or two targets. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedTailRecursionElimination` | Turns a static method's call of itself just before it returns into a branch back to its start, so recursion of that form needs no stack. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedUntakenBranchElimination` | Leaves out the branches and `switch` cases that no value in the program takes: those for an enum value the program never makes, for a `bool` that is always the same, or for a `null` that never occurs. A program that uses an expression tree contains the code only for the kinds of expression it makes. Fails the build at `None` and `O0`, where only `Auto` and `Disabled` are allowed. | `O1`, `O2`, `O3`, `Os`, `Oz` |
| `NetWasmManagedUnwrittenStaticFieldFolding` | Reads a static field no code writes as its default value. | Every level |
| `NetWasmStartupSnapshot` | Sets up the runtime and its collector while building and starts each instance from the result, except in very small programs; see [Startup snapshot](#startup-snapshot). Fails the build at `None` and `O0`, where only `Auto` and `Disabled` are allowed. | `O1`, `O2`, `O3` |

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

## Regular expressions

At `O1` and above, a regular expression whose pattern is a constant becomes
compiled code when you build, as if you had written it with
`[GeneratedRegex]`. Nothing in the source changes:

```csharp
var words = new Regex(@"\b\w+\b", RegexOptions.IgnoreCase);
var valid = Regex.IsMatch(text, "^[0-9]{4}$");
```

The code comes from .NET's own regex source generator, so matches, groups and
exceptions are those of `[GeneratedRegex]`. It applies to `new Regex` and to
the static methods of `Regex`, with or without `RegexOptions.Compiled`, in the
project and in the packages it uses. The options have to be constant too; a
timeout can be any value. `new Regex` still returns a new object every time.

When every pattern in the program is a constant, the regex parser and
interpreter are not in the module at all, so it is smaller as well as faster.
Three test programs (a poker hand parser, an e-mail check and a log line
parser) became 61% to 81% smaller, and ran 1.6 to 3.6 times as fast on an
Apple M1.

These patterns still run in the interpreter:

- A pattern or options the program computes while it runs. One of these keeps
  the parser and interpreter in the module.
- A pattern .NET's generator does not support: `RegexOptions.NonBacktracking`,
  or a backreference that ignores case.
- An invalid pattern, which throws when that line runs, as on desktop .NET.
- The pattern a class that derives from `Regex` passes to its base
  constructor.
- Every pattern at `None` and `O0`, which skip the extra C# compile to keep
  Debug builds fast.

A program that also builds a regex at run time has both the interpreter and
the compiled patterns, so each constant pattern adds to its size, usually 5 KB
to 20 KB at `Oz`. To leave them all to the interpreter, turn this off:

```xml
<PropertyGroup>
  <NetWasmBuildTimeRegex>false</NetWasmBuildTimeRegex>
</PropertyGroup>
```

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
| Frames of inlined methods. An inlined method runs in its caller's frame, so a stack trace leaves it out, and the depth at which the stack runs out changes. | Only `AggressiveInlining` methods are inlined | The optimizer also inlines other methods. At `O1` to `O3` it inlines a small recursive method into itself, so a trace shows about every third of its levels and the recursion can go deeper; `NoInlining` keeps every level | Debug inlines only `AggressiveInlining` methods; Release inlines others too, but never a method into itself, so a trace shows every level | `StackTraceCompilationTests.AnInlinedMethodHasNoFrameOfItsOwn` and `AMethodInlinedIntoItselfHasAFrameForEveryThirdLevel`, `RecursiveInliningCorpusTests` |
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

## Startup snapshot

A program's first work is setting up its runtime: the type tables, the static
fields' roots and the garbage collector's heap. It is the same work for every
instance, so `O1`, `O2` and `O3` do it once, while building. The published
module holds the memory that setup leaves behind, and an instance starts from
there. This shortens the start of each new instance, which matters most for a
service or function whose host makes many of them. It does not change what the
program does, and it costs size, because the finished tables are larger than
the packed form setup reads.

A very small program, such as one that prints a line and exits, keeps its
ordinary start: its setup is so short that restoring the memory would take
longer. The compiler decides by the number of types setup registers.

`Os` and `Oz`, the default outside Debug, leave it off to keep the module
small. A service that wants the faster start at `Oz` turns it on:

```xml
<PropertyGroup>
  <NetWasmStartupSnapshot>Enabled</NetWasmStartupSnapshot>
</PropertyGroup>
```

Only the runtime's own setup runs while building. Static constructors, module
initializers and `Main` run in each instance, as they do without a snapshot, and
environment variables, clocks and random numbers are read there too, so
instances do not share random numbers or keys.

Native libraries are the one place your code can meet it. C and C++ static
constructors run during setup, so they run while building. One that calls the
host, for example to read a clock, fails the build with an error that names the
import. Move that work into a function the program calls, or set
`NetWasmStartupSnapshot` to `Disabled`.

`Enabled` makes a snapshot at every level but `None` and `O0`, whatever the
program's size. `NetWasm.Compiler.Browser` makes no snapshot at any level.
