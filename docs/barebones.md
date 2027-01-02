# Barebones C#

**C# syntax, C++'s rules.** A barebones program has no core library and no garbage collector, and it frees the objects it makes, with
`new`, `Delete` and destructors as in C++. Its modules are about as small as those of Rust's `no_std`.
A module that adds two numbers is 55 bytes, and any WebAssembly engine runs it, with or without WASI.

> **Barebones C# is experimental in 0.19.** Its details, its System library and its settings can still change from one release to the
> next. Tell us what you miss or what surprises you in an [issue](https://github.com/zion-sati/NetWasm/issues). Ordinary NetWasm
> programs are not affected.

Use it for a small module of your own: a plug-in, a codec, a filter or a kernel that a host calls. A program that needs NuGet packages, LINQ,
`async`, reflection or `Console` is an ordinary [NetWasm project](project-kinds.md).

```bash
dotnet new netwasm-barebones -n Adder
cd Adder
dotnet run
```

The project has three files. `Program.cs` holds the methods the module exports, `run.mjs` loads the module and calls them,
and the project file turns barebones on:

```xml
<Project Sdk="NetWasm.Sdk/<version>">
  <PropertyGroup>
    <OutputType>CoreModule</OutputType>
    <TargetFramework>net10.0-netwasm</TargetFramework>
    <NetWasmBarebones>true</NetWasmBarebones>
    <AllowUnsafeBlocks>true</AllowUnsafeBlocks>
  </PropertyGroup>
</Project>
```

`dotnet run` starts `run.mjs` in the Node.js that NetWasm's host tools bring, with the module's path as its first argument
and yours after it. `dotnet publish` writes the module alone, as `Adder.wasm`.

| To | Read |
| --- | --- |
| Export and import functions | [Entry points and the module](#entry-points-and-the-module) |
| Make objects, free them, and throw exceptions | [C# syntax, C++'s rules](#c-syntax-cs-rules) |
| Know what traps and what does not compile | [How it differs from .NET](#how-it-differs-from-net) |
| Use spans, collections, text, mathematics and vectors | [The System library](#the-system-library) |
| Print, read files or answer HTTP | [A module or a component](#a-module-or-a-component) |
| Choose the allocator, share memory or link C | [Memory](#memory) and [Linking a C library](#linking-a-c-library) |
| Compare the sizes with Rust and C++ | [Size beside Rust's `no_std` and C++](#size-beside-rusts-no_std-and-c) |
| Look up a setting or an error | [Settings and errors](#settings-and-errors) |

## Entry points and the module

A barebones program has no `Main`. Its module exports its memory, as `memory`, and each static method marked
`[UnmanagedCallersOnly]` with a name, under that name:

```csharp
using System.Runtime.InteropServices;

public static unsafe class Program
{
    [UnmanagedCallersOnly(EntryPoint = "add")]
    public static int Add(int left, int right) => left + right;

    [UnmanagedCallersOnly(EntryPoint = "sum")]
    public static int Sum(int* values, int count)
    {
        int total = 0;
        for (int i = 0; i < count; i++) total += values[i];
        return total;
    }
}
```

The module imports nothing but the functions the program declares, so any engine runs it, without a NetWasm host and without WASI:

```js
const { instance } = await WebAssembly.instantiate(bytes);
instance.exports.add(2, 40); // 42
```

`[DllImport]` with `[WasmImportLinkage]` imports a function from the module it names:

```csharp
[DllImport("env", EntryPoint = "now"), WasmImportLinkage]
private static extern int Now();
```

When the host's function throws, the exception goes through the program back to the host: see [An exception from the host](#an-exception-from-the-host).

## C# syntax, C++'s rules

`new` calls `malloc`, and `Delete` runs the object's destructor and calls `free`. Nothing else frees an object:

```csharp
using System.Runtime.InteropServices;

public sealed class Texture
{
    public readonly byte[] Pixels;
    public Texture(int size) { Pixels = new byte[size]; }
    ~Texture() { Pixels.Delete(); }
}

public static class Program
{
    [UnmanagedCallersOnly(EntryPoint = "draw")]
    public static int Draw(int size)
    {
        Texture texture = new Texture(size); // malloc for the object, and in its constructor for the array
        texture.Pixels[0] = 255;
        int sum = 0;
        foreach (byte pixel in texture.Pixels) sum += pixel;
        texture.Delete(); // ~Texture, which deletes the array, then free
        return sum;
    }
}
```

| | C# on .NET | Barebones C# | C++ |
| --- | --- | --- | --- |
| Who frees an object | The garbage collector | The program: `node.Delete()` or `Memory.Delete(node)` | The program: `delete node` |
| When a destructor (`~Node`) runs | Some time after the last use, or never | In `Delete`, for the class the object has, then for its bases | In `delete`, the same way when it is virtual |
| What an object holds in its fields, and an array in its elements | Freed when nothing else uses it | Not freed: the destructor deletes what the object owns | The same for raw pointers |
| `Delete` of null | | Does nothing | Does nothing |
| Using a deleted object, or deleting it again | Cannot happen | Undefined | Undefined |
| `Delete` of a string literal | | Traps | Undefined |
| No memory left | Throws `OutOfMemoryException` | Traps at the `new` | Throws `std::bad_alloc` |
| A null reference, an index outside an array | Throws | Traps | Undefined |
| Fields after `new` | Zero | Zero | Not set, unless the program sets them |

Only a `new` that you write makes an object. A closure, a box, a joined string or a `params` array would be one that nothing
deletes, so each is a [build error](#what-the-error-says).

`finally` and `using` run on every way out of a block except a trap, an exception included. No local cleans up by itself, as one can in
C++, so give a class a `Dispose` that deletes it and own it with `using`:

```csharp
public sealed class Buffer : System.IDisposable
{
    private readonly byte[] _bytes = new byte[256];
    public void Dispose() => this.Delete();
    ~Buffer() { _bytes.Delete(); }

    public static void Use()
    {
        using Buffer buffer = new Buffer();
        // buffer.Dispose() runs at the end of the method.
    }
}
```

`Delete` is an extension method in the namespace `NetWasm`, which a barebones project imports by itself; `<Using Remove="NetWasm" />`
in the project turns that off. A class with a `Delete()` method of its own hides it, and the build warns (`NW1033`):
`Memory.Delete(row)` still frees such an object.

Storing an object in an array of a class checks that the array can hold it, as in .NET, unless the class is `sealed`.

### Programs without `new`

Structs, `stackalloc`, pointers, `static` fields and string literals need no heap: literals are static data. A generic
method constrained to an interface (`static int Area<T>(T shape) where T : IShape`) calls a struct's method without a
box, and a `foreach` over an enumerator that is a struct makes no object. A program that uses only these has no allocator in its
module.

A `stackalloc` of a constant size is a part of its method's stack frame, as a local array is in C and Rust, and costs no code of its
own beyond clearing it. One whose size the program computes, or one inside a loop, takes its memory from the stack when it runs.

### Exceptions

`throw`, `try`, `catch`, `catch when`, `finally` and `using` work, with exception classes of your own that derive from `Exception`:

```csharp
public sealed class TooLarge : Exception
{
    public readonly int Limit;
    public TooLarge(int limit) { Limit = limit; }
}

public static class Loader
{
    private static void Check(byte[] pixels)
    {
        if (pixels.Length > 1024) throw new TooLarge(1024);
    }

    public static int Load(int size)
    {
        byte[] pixels = new byte[size];
        try
        {
            Check(pixels);
            return size;
        }
        catch (TooLarge error)
        {
            return error.Limit;
        } // The exception is deleted here.
        finally
        {
            pixels.Delete(); // The array is the program's to delete.
        }
    }
}
```

`throw new` makes the exception with `malloc`. The end of the last `catch` that handles it runs its destructor and frees it, on every way
out of that `catch`. `throw;` and `throw error;` pass the same object on, so it lives until a `catch` further out ends. That leaves three
rules:

- Do not keep a caught exception after its `catch`. `throw new LoadFailed("...", error)` keeps one as `InnerException`, which refers to
  freed memory when this `catch` has ended. Copy what you need out of it instead.
- Do not `Delete` a caught exception yourself.
- Throw a new object each time. C# programs often keep one exception in a static field and throw it again and again. Here the first `catch` that
  ends deletes it, and the next `throw` would use freed memory.

Only a `throw` throws. A null reference, a bad index, a division by zero, a failed cast and `checked` overflow trap, and so does `new`
without memory: no `catch` sees them and no `finally` runs. An exception that leaves a static constructor traps as well. The one other
thing that throws is a generic method that calls itself with a larger type each time, such as `F(new Wrapped<T>(value))` in `F<T>`: the
first few levels are compiled, the build warns (`NW1021`), and the call past them throws.

An exception that no `catch` takes leaves the module through the export that the host called: JavaScript gets a `WebAssembly.Exception`,
and Wasmtime ends the call with an error. Create a new instance after that, as after a trap.

`Exception` has `Message` and `InnerException`. `Message` is empty when the program gave no text. There is no stack trace.

| | C# on .NET | Barebones C# | C++ |
| --- | --- | --- | --- |
| Who frees an exception | The garbage collector | Its last `catch`, as it ends | The same |
| An exception nobody catches | Ends the process | Leaves the module, and the host gets it | Ends the program |
| An exception from a function of the host | `catch (JSException)` takes one from JavaScript | Passes every `catch`. [`finally` and `using` run for it](#an-exception-from-the-host) | Only `catch (...)` takes it. Destructors run for it when the program is built with exceptions |
| An exception that another replaces, thrown in a `catch` or `finally` | Freed when nothing else uses it | Deleted at once | The same in a `catch`. A destructor that throws then ends the program |
| When a `when` condition runs | Before any `finally` that the exception passes | [After those inside its `try`](#a-condition-runs-after-the-inner-finally-blocks) | |
| A destructor that throws | Ends the process | Traps | Ends the program |

A program that has a `throw` or a `catch` needs an engine with WebAssembly exception handling, such as Node.js 24, Chrome 137, Firefox
131, Safari 18.4 or Wasmtime 50. One that has neither runs anywhere and has no byte of any of this. The first `throw` costs little beside the
allocator that its `new` brings: a module that throws one exception and catches it is 2,315 bytes, of which about 2,000 are `malloc` and
`free`.

#### An exception from the host

A function that the program imports can throw too. The exception belongs to the host, so no `catch` of the program takes it, not even
`catch` alone, but the clean-ups on its way run:

```csharp
[DllImport("env", EntryPoint = "read"), WasmImportLinkage]
private static extern int Read(); // JavaScript: () => { throw new Error("no data"); }

try { return Read(); }
catch { return -1; }        // Does not run. In .NET it would.
finally { s_open = false; } // Runs, and then the host gets its own Error back.
```

In a program that has no `throw` and no `catch`, a `finally` is plain code that follows its `try`, and the host's exception passes it by.
C++ makes the same difference between a program built with exceptions and one without. So the first `throw` or `catch` that you add to a
program turns on its clean-ups for the host's exceptions.

#### A condition runs after the inner `finally` blocks

.NET asks every `when` condition first, then runs the `finally` blocks on the way to the `catch` it found. A barebones program asks a
condition when the exception reaches its `catch`, when those `finally` blocks have run:

```csharp
int state = 0;
try
{
    try { state = 1; throw new TooLarge(1024); }
    finally { state = 2; }
}
catch (TooLarge) when (state == 1) { return "first"; }  // .NET
catch (TooLarge) { return "second"; }                    // Barebones C#: state is 2.
```

A condition that throws counts as false, as in .NET, and what it threw is deleted.

## How it differs from .NET

This section and the tables of the [System library](#the-system-library) list every difference. No optimization level turns barebones on or
changes what such a program does.

| C# | .NET | Barebones |
| --- | --- | --- |
| Using a null reference | Throws `NullReferenceException` | Traps (`unreachable`): the instance stops |
| An index outside a string | Throws `IndexOutOfRangeException` | Traps |
| An index outside an array, a negative length, an object an array cannot hold | Throws `IndexOutOfRangeException`, `OverflowException` or `ArrayTypeMismatchException` | Traps |
| Running out of stack | Ends the process | Traps |
| Overflow in `checked` code | Throws `OverflowException` | Traps |
| `Value` of a null `int?` | Throws `InvalidOperationException` | Traps |
| Integer division by zero, and the smallest integer divided by -1 | Throws `DivideByZeroException` or `OverflowException` | Traps |
| A cast to a class the object is not | Throws `InvalidCastException` | Traps |
| A static constructor that fails | Throws the constructor's own exception, now and at every later use | Traps at the first use |
| `new` of a class or an array | Makes an object that the garbage collector frees | Makes an object that the program frees with [`Delete`](#c-syntax-cs-rules) |
| A `params` array | Makes an object | Does not compile. `params ReadOnlySpan<int>` does, and makes none |
| A lambda, local function or method group used as a delegate, and the variables it captures | Makes an object | Does not compile (`NW1028`) |
| A value type converted to `object` or an interface | Boxes it | Does not compile, unless the box is only the receiver of one call, which takes the value itself. `Equals` and `GetHashCode` of an enum or of a plain struct box too: compare enums with `==`, and make the struct a `record struct` |
| `+` or `$"..."` on strings, and any library call that makes an object | Makes a string or object | Does not compile. Write `arena.String($"...")` with [an arena](#an-arena), or write the text into your own memory with [`TryWrite`](#text-and-numbers) |
| `foreach` over an enumerator that is a class, an iterator (`yield`), an `async` method | Makes an object | Does not compile |
| `throw` | Throws an object that the garbage collector frees | Throws an object that the last `catch` [deletes](#exceptions) |
| `catch`, `catch when` | Handle every exception | Handle what the program throws. A condition runs after the inner `finally` blocks |
| `finally`, `using` | Run on every way out of the block | Run on every way out but a trap |
| `lock` | Takes a lock | Does not compile |

A `catch` does not take a trap. The host sees it: JavaScript gets a `WebAssembly.RuntimeError`, and Wasmtime ends the call
with an error. Create a new instance after a trap: the old one keeps whatever state it stopped in, such as a static
constructor that ran half way.

A read or write through a null pointer (`*(int*)null`) is undefined in C#, and as in any NetWasm program it reads or
writes the start of memory.

### What needs a runtime

| C# | .NET | Barebones |
| --- | --- | --- |
| `Main` | Starts the program | Does not compile: the host calls the entry points |
| `[DllImport]` without `[WasmImportLinkage]` | Calls a native library, or throws `DllNotFoundException` | Calls a library the program [links](#linking-a-c-library); does not compile when it links none of that name |
| `[JSImport]`, `[JSExport]` | Reach a NetWasm host | Do not compile |
| The C# that `NetWasmWit` generates for a WIT world | Calls and implements the world | Does not compile: a program [declares the functions](#importing-more-of-wasi) itself |
| `typeof`, `GetType()` | Give a `Type` object | Do not compile, but for [comparing two types](#tuples-records-and-strings) |
| `delegate* unmanaged` | Calls any native function | Calls the program's own `[UnmanagedCallersOnly]` methods and the functions of its linked libraries |
| A module initializer | Runs before the module's first use | Runs when the host instantiates the module |

### What the error says

`nwc` checks the whole program before it compiles any of it, and one error names every site: the method, the source line
(the IL offset when the assembly has no symbols) and the construct. An object C# makes without a `new` is named by what
makes it, such as a closure or a delegate. One made inside the System library is reported at your call that reaches it. The check reads the program as the dev build
does, so a program that compiles at one optimization level compiles at all of them.

Code that no entry point reaches is not compiled, so it is not an error.

The C# compiler reports some of these first, as a type or member the System library does not have: `CS0518` or `CS0656` for
joining strings, for instance.

## The System library

The SDK brings a small System library in place of .NET's core library. Its names and results are .NET's, and most of its code is too. A module
holds only what the program calls, so the library costs nothing by being there. There is no `Console`.

It has what C# itself needs (`int`, `string`, `Attribute`, `Nullable<T>`, and what `init`, `volatile`, `fixed`, extension methods, `using`,
`foreach`, the `unmanaged` constraint, `required` and `static abstract` members and `extension` blocks ask for), the attributes that import, export and lay out what crosses the module's edge
(`UnmanagedCallersOnly`, `DllImport`, `WasmImportLinkage`, `StructLayout`, `FieldOffset`), `NativeMemory`'s `Alloc`, `Free`, `Clear`, `Fill` and
`Copy`, and the parts below.

### Tuples, records and strings

Tuples work, with names, deconstruction, swaps and `==`. A tuple is a struct, so a method that returns two values in one compiles to the
same bytes as one with two `out` parameters. Two strings compare by their characters, with `==`, `Equals`, `switch` and `is "text"`.

| C# | C# on .NET | Barebones C# | C++ |
| --- | --- | --- | --- |
| `(int Low, int High) range` | A struct | The same, without `ToString` and `CompareTo` | `std::pair`, `std::tuple` |
| `(a, b) = (b, a)` | Swaps | The same | `std::swap` |
| `left == right` with two strings | Compares the characters | The same | The same with `std::string`. Two `const char*` compare their addresses |
| `record struct Point(int X, int Y)` | A struct that compares its fields, and that `with` copies | The same | A `struct` with `operator== = default` |
| `record Row(int Id)` | A class that compares its type and its fields | The same. `new` makes one and the program [deletes](#c-syntax-cs-rules) it | A class with a virtual comparison of your own |
| `row with { Id = 2 }`, `Row` a record class | Makes a new object | Does not compile: the object would have no `new` in the source | A copy made with `new Row(row)` |
| `ToString()` of a record | Makes a string of its fields | Does not compile where the program calls it | `operator<<` or `std::format`, which you write |
| `GetHashCode()` of a record or a tuple | Computes a number from its fields | The same, with the same number in every run | `std::hash`, which you write |
| `new string(span)` | Makes a string, or returns the one empty string | Makes a string that the program deletes, an empty one too | `std::string(view)` |
| `shape.GetType() == typeof(Square)` | Asks for the exact class | The same, also `shape?.GetType()` and, in a generic method, `typeof(T) == typeof(int)`. No other use of `GetType()` or `typeof` compiles | `typeid(shape) == typeid(Square)` |

A record compares its fields as .NET does: strings by their characters, two values that are not a number as equal, and an object by its
`Equals`. A field whose type is a struct of your own needs that struct to be a `record struct` or to implement `IEquatable<T>`, because
.NET compares any other one in a box. A record that the program never compares adds no code for it, and neither does a `ToString`,
`GetHashCode` or copy that the program does not ask for.

### Spans

`Span<T>` and `ReadOnlySpan<T>` are .NET's own code: `Slice`, ranges, `foreach`, `CopyTo`, `TryCopyTo`, `Fill`, `Clear` and `==`, with
`AsSpan`, `SequenceEqual`, `StartsWith` and `EndsWith` beside them. They call no allocator. A span does not keep its memory alive, so one
over an array that the program has deleted is as invalid as the array. Copying and filling compile to WebAssembly's `memory.copy` and
`memory.fill`.

```csharp
static int CountWords(ReadOnlySpan<char> text)
{
    int words = 0;
    bool inside = false;
    foreach (char c in text)
    {
        if (c != ' ' && !inside) words++;
        inside = c != ' ';
    }
    return words;
}

static int Words(string line) => CountWords(line.AsSpan()[1..]);
```

| C# | C# on .NET | Barebones C# | C++ |
| --- | --- | --- | --- |
| `Span<int> both = [a, b]`, `params ReadOnlySpan<int>` | Values in the method's own memory | The same. `int[] both = [a, b]` is an array to delete, as with `new` | `int both[] = {a, b}`, `std::initializer_list` |
| `Span<int> part = values.AsSpan(2, 5)`, `text[1..^1]` | An address and a length, over an array, a string, a `stackalloc` or a variable | The same | `std::span`, `std::string_view` |
| `part[9]`, `part.Slice(9)` or `part.CopyTo(small)` past the end | Throws | Traps | Undefined |
| `"GET "u8`, `ReadOnlySpan<int> primes = [2, 3, 5]` | Static data | The same | A `constexpr` array |
| `span.ToString()`, `span.ToArray()` | Makes a string or an array | Does not compile: write `new string(span)`, or `new int[span.Length]` and `CopyTo` | |

### Mathematics and bits

`Math`, `MathF`, `BitOperations` and `BinaryPrimitives` are .NET's own code too, without the methods that take `Half`, `Int128` or a span to
reverse, and without `BitOperations.Crc32C`. `double` and `float` have their constants and tests, such as `double.IsNaN`, and
`BitConverter` gives a number's bits. `Min`, `Max`, `Abs`, `Sqrt`, `Floor`, `Ceiling`, `Truncate` and `PopCount` are single WebAssembly
instructions. The others that .NET takes from the C library come from the musl archive that the SDK links, and a module holds only those it
calls: `Math.Atan2` is about 0.9 KB, `Math.Exp` 2.8 KB, and `Math.Sin` and `Math.Pow` about 7 KB, most of it tables of numbers. Your own
`NativeLibrary` comes first, so one that defines `sin` replaces it.

| C# | C# on .NET | Barebones C# | C++ |
| --- | --- | --- | --- |
| `Math.Sin(angle)`, `MathF.Sqrt(length)` | Calls the C library, or is an instruction | The same, and the same bits as other NetWasm programs | `std::sin(angle)`, `std::sqrt(length)` |
| `Math.Round(value, 2)` of a `double` | Rounds to a number of digits | Does not compile: write `Math.Round(value * 100) / 100`. Of a [`decimal`](#decimal) it does | `std::round(value * 100) / 100` |
| `BitOperations.PopCount(bits)`, `BitOperations.Log2(bits)` | An instruction, or a few | The same | `std::popcount(bits)`, `std::bit_width(bits) - 1` |
| `BinaryPrimitives.ReadInt32BigEndian(bytes)` | Reads four bytes in that order | The same | `std::byteswap` of a `memcpy` |

### decimal

`decimal` calculates with .NET's own code: literals and constants, default parameters, the operators, the conversions, and `Math`'s
`Round`, `Floor`, `Ceiling`, `Truncate`, `Abs`, `Min`, `Max`, `Clamp` and `Sign`. It is a struct of 16 bytes and needs no memory of its own:

```csharp
static int Total(ReadOnlySpan<byte> price, int count, Span<byte> destination)
{
    if (!decimal.TryParse(price, out decimal each)) return 0;
    decimal total = Math.Round(each * count * 1.175m, 2, MidpointRounding.AwayFromZero);
    return total.TryFormat(destination, out int length) ? length : 0;
}
```

A price of `19.90` and a count of 3 write `70.15`. All 28 or 29 digits are exact, and a number keeps its zeros: `1.10m` is written as `1.10`.

| C# | C# on .NET | Barebones C# | C++ |
| --- | --- | --- | --- |
| `a + b`, `a * b`, `a / b`, `a % b` | Throws `OverflowException` when the result is too large, and `DivideByZeroException` | The same results. The errors trap | No such type |
| `(int)price`, `(decimal)ratio` | Throws `OverflowException` for what does not fit | The same results, and traps | |
| `price.TryFormat(buffer, out int length, "F2")`, `$"{price:F2}"` | Writes the number | The same, with the formats `G`, `F` and `E` | |
| `price.ToString()` | Allocates a string | Does not compile: use `TryFormat`, `$"{price}"` in a `TryWrite`, or an [arena](#an-arena) | |
| `decimal.GetBits(price)`, `new decimal(array)` | Allocates, or takes an array | `decimal.GetBits(price, span)` and `new decimal(span)` | |

At `Oz`, adding two `decimal`s is 3.3 KB and writing the sum 1 KB more. Multiplying is 2.8 KB, dividing 3.9 KB, comparing 0.6 KB, and
reading one 1.9 KB. Reading a price, multiplying, rounding and writing it, as above, is 6.7 KB (2.9 KB with gzip).

### Dates and times

`DateTime`, `DateTimeOffset`, `DateOnly`, `TimeOnly` and `TimeSpan` are .NET's own code: the constructors, properties, arithmetic and
comparisons, and the conversions to and from Unix, file and OLE Automation time. They are structs, so nothing is allocated, and a module
holds only what it calls. They write and read ISO 8601:

```csharp
static int AddDay(ReadOnlySpan<char> text, Span<char> destination)
{
    if (!DateTimeOffset.TryParse(text, out DateTimeOffset time)) return 0;
    return time.AddDays(1).TryFormat(destination, out int length, "O") ? length : 0;
}
```

`2028-02-28T09:30:00+01:00` becomes `2028-02-29T09:30:00.0000000+01:00`.

There is no clock: a module that imports nothing has nowhere to read the time from, so `DateTime.UtcNow`, `Now` and `Today` are not
there. Import the clock that your host has, and make a `DateTime` of its number:

```csharp
// WASI Preview 1, in a module
[DllImport("wasi_snapshot_preview1", EntryPoint = "clock_time_get"), WasmImportLinkage]
private static extern int ReadClock(int clock, long precision, long* nanoseconds);

long nanoseconds;
ReadClock(0, 0, &nanoseconds);
DateTime now = DateTime.UnixEpoch.AddTicks(nanoseconds / 100);
```

```csharp
// WASI 0.3, in a component
private struct Instant { public long Seconds; public uint Nanoseconds; }

[DllImport("wasi:clocks/system-clock@0.3.2", EntryPoint = "now"), WasmImportLinkage]
private static extern void ReadClock(Instant* time);

Instant time;
ReadClock(&time);
DateTime now = DateTime.UnixEpoch.AddTicks(time.Seconds * TimeSpan.TicksPerSecond + time.Nanoseconds / 100);
```

```csharp
// A function of your host, such as JavaScript's { env: { now: Date.now } }
[DllImport("env", EntryPoint = "now"), WasmImportLinkage]
private static extern double Milliseconds();

DateTime now = DateTime.UnixEpoch.AddMilliseconds(Milliseconds());
```

A `DateTime` made this way has the kind `Utc`, as `UtcNow` has.

| C# | C# on .NET | Barebones C# | C++ |
| --- | --- | --- | --- |
| `start.AddMonths(1) - start` | A `TimeSpan` | The same | `std::chrono::year_month_day` arithmetic |
| `DateTime.UtcNow`, `DateTimeOffset.Now`, `DateTime.Today` | Reads the system's clock | Does not compile: import a clock, as above | `std::chrono::system_clock::now()` |
| `time.TryFormat(buffer, out int length, "O")`, `$"{time:O}"` | Writes ISO 8601 | The same | `std::format("{:%FT%T}", time)` |
| `DateTime.Parse(text)` | Reads what the culture allows | Reads ISO 8601, to .NET's value. Anything else traps, and makes `TryParse` return `false` | `std::chrono::parse` |

The formats are the ones that no culture changes, in .NET's invariant culture. Another format traps:

| Type | Formats | What it reads |
| --- | --- | --- |
| `DateTime`, `DateTimeOffset` | `O`, `s`, `u`, `R`, `G` and none | `2028-02-29`, then optionally `T` or a space and a time, and `Z` or an offset such as `+01:00` |
| `DateOnly` | `O`, `R`, `d` and none | `2028-02-29` |
| `TimeOnly` | `O`, `R`, `t` and none | `09:30`, `09:30:15` or `09:30:15.25` |
| `TimeSpan` | `c`, `g`, `G` and none | `1.02:03:04.5`, which is the format `c` |

| | .NET | Barebones |
| --- | --- | --- |
| The local time zone | The computer's | UTC. `ToLocalTime`, `LocalDateTime` and `TimeZoneInfo` are not there, and `ToUniversalTime` changes only the kind of a `DateTime` |
| `DateTime.Parse` of a text with `Z` or an offset | The local time, with the kind `Local` | The same on a computer set to UTC: that time in UTC, with the kind `Local`. `DateTimeStyles.RoundtripKind` makes the kind of a text with `Z` `Utc` |
| Patterns such as `yyyy-MM`, `ParseExact`, names of months, `Calendar` | Work | Are not there |
| Spaces around the text, a date or a time in another order, `TimeSpan.Parse` of other forms than `c` | Are read | Are not read |
| `TimeSpan.FromDays(1, 2, 3)` and the other `From` methods that take several parts | Work | Are not there: use the constructor, or add the parts |

At `Oz`, adding months to a `DateTime` is 0.8 KB, writing one as `O` 3.1 KB, and reading one 2.4 KB. Reading and writing a `TimeOnly` is
1.7 KB, and a `TimeSpan` 2.1 KB. Without a format, a `DateTime` is written in 0.4 KB.

### Guid

`Guid` is .NET's own code too: it reads and writes the formats `D`, `N`, `B`, `P` and `X` as UTF-16 and UTF-8, and its comparisons and
bytes are .NET's.

```csharp
static int ToPlain(ReadOnlySpan<byte> text, Span<byte> destination) =>
    Guid.TryParse(text, out Guid id) && id.TryFormat(destination, out int length, "N") ? length : 0;
```

A module that imports nothing has no random numbers either, so `NewGuid` and `CreateVersion7` are not there. Import the ones that your
host has:

```csharp
// WASI 0.3, in a component
[DllImport("wasi:random/random@0.3.2", EntryPoint = "get-random-u64"), WasmImportLinkage]
private static extern ulong GetRandom();

private static Guid NewGuid()
{
    Span<ulong> random = [GetRandom(), GetRandom()];
    Span<byte> bytes = MemoryMarshal.AsBytes(random);
    bytes[7] = (byte)(bytes[7] & 0x0F | 0x40); // version 4
    bytes[8] = (byte)(bytes[8] & 0x3F | 0x80); // the usual variant
    return new Guid(bytes);
}
```

In a plain module, `random_get` of `wasi_snapshot_preview1` fills the bytes:
`private static extern int ReadRandom(byte* bytes, nuint length);`

| C# | C# on .NET | Barebones C# | C++ |
| --- | --- | --- | --- |
| `Guid.NewGuid()` | Makes one from the system's random numbers | Does not compile: import random numbers, as above | `UuidCreate`, or a library |
| `Guid.Parse(text)` | Throws when the text is not a `Guid` | Traps, as the other types do | |
| `id.ToString()` | Allocates a string | Does not compile: use `TryFormat`, `$"{id}"` in a `TryWrite`, or an [arena](#an-arena) | |
| `id.ToByteArray()`, `new Guid(array)` | Allocates, or takes an array | `TryWriteBytes` and `new Guid(span)` | |

Two texts that .NET reads are not read here: one with spaces inside the format `X`, and one with white space around it that is not ASCII.

At `Oz`, writing a `Guid` is 0.8 KB, writing it in a format that the program names 3.6 KB, and reading one 7.1 KB (2.2 KB with gzip),
because the text may be in any of the five formats.

### Sorting and searching

Spans and arrays have `Sort`, `BinarySearch`, `IndexOf`, `LastIndexOf`, `Reverse` and `Fill`. Spans also have `Contains`, `IndexOfAny`,
`IndexOfAnyExcept`, `Count`, `Replace` and `SequenceCompareTo`. `Sort` is .NET's own code, so elements that are equal end in the same
places as on .NET. It orders numbers, `char`, `bool`, and types that implement `IComparable<T>`. Strings have no order of their own here,
because .NET's depends on the culture: pass a comparer. A comparer that is a struct makes no object:

```csharp
readonly struct ByLength : IComparer<string>
{
    public int Compare(string x, string y) => x.Length - y.Length;
}

static void Order(Span<string> names) => names.Sort(new ByLength());
```

| C# | C# on .NET | Barebones C# | C++ |
| --- | --- | --- | --- |
| `values.AsSpan().Sort()`, `Array.Sort(keys, items)` | Sorts in place, equal ones in any order | The same order as .NET. A type without an order does not compile | `std::sort` |
| `text.IndexOf(' ')`, `values.BinarySearch(9, order)` | An index, or a negative number | The same | `std::find`, `std::lower_bound` |

### Collections

`List<T>`, `Dictionary<TKey, TValue>`, `HashSet<T>`, `Queue<T>` and `Stack<T>` have .NET's names and results. Each keeps its elements in
memory of its own, which growing, `Dispose` and `Delete` free:

```csharp
static int Repeated(ReadOnlySpan<int> values)
{
    using Dictionary<int, int> counts = new Dictionary<int, int>();
    foreach (int value in values) counts[value] = counts.GetValueOrDefault(value) + 1;
    int repeated = 0;
    foreach (var (value, count) in counts)
    {
        if (count > 1) repeated++;
    }
    return repeated;
} // The dictionary and its memory are freed here.
```

`Dispose` deletes the collection itself, so do not use it afterwards. The objects inside stay the program's: delete them before the
collection if nothing else owns them.

| C# | C# on .NET | Barebones C# | C++ |
| --- | --- | --- | --- |
| `using List<int> ids = [];`, `ids.Add(7)` | An object with an array inside, and the garbage collector frees both. A `List` has no `Dispose` | An object with memory of its own. `using`, `Dispose` or `Delete` frees both | `std::vector`, which frees itself |
| `new Dictionary<int, int>()`, `new HashSet<string>()` | The same | The same as a `List` | `std::unordered_map`, `std::unordered_set` |
| `ids.Where(id => id > 3)`, `ids.ToArray()` | Makes objects | Does not compile: write the loop | |

What throws in .NET traps: a missing key, a key added twice, a null key, `Pop` or `Dequeue` of nothing, an index outside a list, and
changing a collection inside a `foreach` over it. In a `Dictionary`, `Remove` and setting a key that exists may be called there, as in .NET.
A comparer or an `Equals` of yours must not change the collection that is calling it: the collection would go on with memory that it has
already freed.

| | .NET | Barebones |
| --- | --- | --- |
| Methods that take a delegate, such as `list.Find(...)` and `list.Sort((x, y) => ...)` | Work | Are not there. `Sort` and `BinarySearch` take a comparer |
| Methods that take another collection, such as `list.AddRange(other)` and `set.UnionWith(other)` | Take any `IEnumerable<T>` | `AddRange` and `InsertRange` take a span, and `CollectionsMarshal.AsSpan(list)` is one over a list. The others are not there |
| `foreach` over a collection as an `IEnumerable<T>` | Works | Does not compile: loop over the collection itself |
| `Capacity` of a `Dictionary` or `HashSet` | A prime number | A power of two |
| The order of a `Dictionary` or `HashSet` | The order of adding, until something is removed | The same, except for what is added after a `TrimExcess` |
| The hash code of a string, a record or a tuple, and what `HashCode` gives | Another one in each run | The same in every run |

Keys are numbers, `char`, `bool`, enums, strings, records, tuples, classes, and structs that implement `IEquatable<T>`. A class without an
`Equals` of its own is compared by its address. A key whose hash codes someone else chooses, such as text from the network, can be made to
collide, because every run computes the same hash code: give such a dictionary an `IEqualityComparer<string>` with a secret seed.
`HashCode.Combine` and `HashCode.Add` join hash codes.

At `Oz`, a program that fills and reads a `List<int>` is 0.3 KB larger than one that does it with an array, one with a `HashSet<int>` 0.7 KB
larger than an empty object, and one with a `Dictionary<int, int>` 1.2 KB. Each further element type is compiled for itself, as a C++
template is.

### Text and numbers

.NET makes a string for `$"..."` and `ToString()`. A barebones program writes the text into memory it has: `TryWrite` takes the same
`$"..."` and makes no object. It is on `Span<char>`, and `Utf8.TryWrite` in `System.Text.Unicode` writes UTF-8:

```csharp
static int Report(Span<byte> buffer, int id, double seconds) =>
    Utf8.TryWrite(buffer, $"request {id:D6} took {seconds:F3} s", out int length) ? length : 0;
```

The braces take the integer types, `double`, `float`, `decimal`, `bool`, `char`, `Guid`, the dates and times, strings and spans of characters,
with an alignment and a format.
Cast an enum to its number. The numbers have `TryFormat`, `Parse` and `TryParse` over spans of `char` and of UTF-8 bytes.

| | Formats | What `Parse` and `TryParse` take |
| --- | --- | --- |
| Integers | `G`, `D`, `X`, `B` and their number of digits | `NumberStyles.Integer`, `HexNumber`, `BinaryNumber` and their parts |
| `double`, `float` | `G`, `R`, `F`, `E` and their number of digits | `NumberStyles.Float`, `AllowThousands` and their parts |
| `decimal` | `G`, `F`, `E` and their number of digits | `NumberStyles.Number`, `AllowExponent` and their parts |

They give the characters and the bits that .NET gives with the invariant culture: the shortest text that reads back as the same number, and
the nearest number to any text. A `decimal` is written with all its digits. There are no cultures, so an `IFormatProvider` changes nothing. Any other format, such as `N`, `C` or
`#.00`, traps.

| C# | C# on .NET | Barebones C# | C++ |
| --- | --- | --- | --- |
| `Utf8.TryWrite(buffer, $"{x:F2} m", out int length)` | Writes into the buffer, or returns `false` when it is full | The same, for numbers, `bool`, `char` and text | `std::format_to_n` |
| `count.TryFormat(buffer, out int length, "x8")` | Writes a number | The same, with the formats above | `std::to_chars` |
| `int.TryParse(text, out int count)`, `double.Parse(text)` | Reads a number from a span. `Parse` throws when it is none | The same. `Parse` traps | `std::from_chars` |

A module holds only what it calls. At `Oz`, `TryFormat` of an `int` is about 0.3 KB, `int.TryParse` 0.6 KB, an interpolated text with two
integers 1.3 KB, and the text of a `double` 3.8 KB, as is `double.TryParse`.

### Building text

`StringBuilder` collects text of a length that the program does not know. It has `Append` for the types above, `Append($"...")`, `AppendLine`,
`Insert`, `Remove`, `Replace` of a character, `Clear`, `Length`, an indexer and `CopyTo`. Its characters are in one piece of memory that
grows, and `using` or `Delete` frees it:

```csharp
static int Join(ReadOnlySpan<int> values, Span<char> destination)
{
    using StringBuilder text = new StringBuilder();
    foreach (int value in values) text.Append($"{value}, ");
    int length = Math.Min(text.Length, destination.Length);
    text.CopyTo(0, destination, length);
    return length;
}
```

| C# | C# on .NET | Barebones C# | C++ |
| --- | --- | --- | --- |
| `builder.Append($"{x}, {y}")` | Writes into the builder's memory | The same | `std::format_to` a `std::back_inserter` |
| `builder.ToString()` | Makes a string | Does not compile: write [`arena.String($"{builder}")`](#an-arena) | `stream.str()` |

### UTF-8 and buffers

`Utf8.ToUtf16` and `Utf8.FromUtf16` turn a span of UTF-8 into characters and back. `ArrayBufferWriter<T>` collects values of a count that the
program does not know: the writer asks it for room, fills that, and says how much it used.

```csharp
static void Write(IBufferWriter<byte> output, ReadOnlySpan<char> text)
{
    Utf8.FromUtf16(text, output.GetSpan(text.Length * 3), out int read, out int written);
    output.Advance(written);
}
```

| C# | C# on .NET | Barebones C# | C++ |
| --- | --- | --- | --- |
| `Utf8.ToUtf16(bytes, characters, out int read, out int written)` | Writes U+FFFD for what is not UTF-8, or stops there when `replaceInvalidSequences` is `false` | The same | `MultiByteToWideChar`, or ICU |
| `using ArrayBufferWriter<byte> output = new ArrayBufferWriter<byte>();` | An object with an array inside. It has no `Dispose` | An object with memory of its own. `using`, `Dispose` or `Delete` frees both, and the spans it gave | `std::vector` with `resize` |
| `output.GetSpan(size)` | The part of the array that is not used yet, zero at first | The same, but what it holds is not set | |
| `output.GetMemory(size)`, `output.WrittenMemory` | A `Memory<T>` | Are not there, and a class of yours that implements `IBufferWriter<T>` needs no `GetMemory` | |

### An arena

`Arena`, in the namespace `NetWasm`, hands out memory that is all freed at once. It suits strings and buffers that live as long as one request,
one file or one frame:

```csharp
using Arena arena = new Arena();
string name = arena.String($"{first} {last}");
Span<int> scores = arena.Span<int>(count);
// Everything is freed here.
```

`arena.String` writes the parts straight into the arena, so nothing is copied, and `arena.String(span)` copies characters. `arena.Span<T>`
gives values that are zero. An arena takes 1 KB from `malloc`, then blocks that are each twice as large, up to 64 KB, and a larger one for
a request that needs it. Nothing it handed out ever moves.

- `new Arena(stackalloc byte[1024])` starts in memory of yours, and calls `malloc` only when that is full.
- `arena.Reset()` empties it and keeps its memory, for a loop that handles one message after another.
- An `Arena` value is one pointer. A copy of it, in a parameter or a field, is the same arena, so `Dispose` only one of them.
- What it handed out is gone after `Dispose` or `Reset`. Do not call `Delete` on a string from an arena.
- `arena.Own(new List<int>())` returns the list and makes the arena its owner: `Dispose` and `Reset` delete it, the last object first. It
  takes any object that you would otherwise delete yourself. Do not delete an object that an arena owns.
- `arena.String(length, out Span<char> characters)` makes a string for you to write, where .NET has `string.Create`. Write all of its
  characters: what they are before is not set.

| C# | C# on .NET | Barebones C# | C++ |
| --- | --- | --- | --- |
| `arena.String($"{x}, {y}")` | Not in .NET | Makes a string that is freed with the arena | `std::pmr::monotonic_buffer_resource` |
| `arena.Own(new Tree())` | Not in .NET | The arena deletes the object, which runs its destructor and frees it | A vector of `std::unique_ptr` beside the memory |

### Random numbers

`new Random(seed)` draws the numbers that .NET draws from that seed. It is one object, and its `Delete` frees all of it. A module that
imports nothing has nowhere to take a seed from, so there is no `new Random()`. Import one, such as [`wasi:random`](#importing-more-of-wasi).
The numbers are not for secrets.

| C# | C# on .NET | Barebones C# | C++ |
| --- | --- | --- | --- |
| `new Random(42)` | An object that the garbage collector frees | The same numbers, from an object that the program [deletes](#c-syntax-cs-rules) | `std::mt19937`, with other numbers |
| `new Random()`, `Random.Shared` | Takes a seed from the system | Does not compile: give it a seed | `std::random_device` |

### Vectors

`Vector128<T>` is WebAssembly's vector of 128 bits, and each method of it that a program calls becomes one SIMD instruction or a few. `T` is
an integer of 1 to 8 bytes, `nint`, `nuint`, `float` or `double`. As on .NET, read text as `ushort` instead of `char`:

```csharp
using System.Numerics;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;

static int CountSpaces(ReadOnlySpan<char> text)
{
    ref ushort first = ref MemoryMarshal.GetReference(MemoryMarshal.Cast<char, ushort>(text));
    Vector128<ushort> space = Vector128.Create((ushort)' ');
    int count = 0, index = 0;
    for (; index <= text.Length - Vector128<ushort>.Count; index += Vector128<ushort>.Count)
    {
        Vector128<ushort> matches = Vector128.Equals(Vector128.LoadUnsafe(ref first, (nuint)index), space);
        count += BitOperations.PopCount(matches.ExtractMostSignificantBits());
    }
    for (; index < text.Length; index++)
    {
        if (text[index] == ' ') count++;
    }
    return count;
}
```

| C# | C# on .NET | Barebones C# | C++ |
| --- | --- | --- | --- |
| `Vector128.LoadUnsafe(ref first) + step` | A vector of 128 bits: one instruction, or a loop where the processor has none | One WebAssembly instruction for each | `wasm_i32x4_add(wasm_v128_load(first), step)` |

`System.Runtime.Intrinsics.Wasm` has the instructions themselves: `PackedSimd`, such as `PackedSimd.Swizzle` and `PackedSimd.AddSaturate`, and
`RelaxedSimd` for a project that sets [`NetWasmRelaxedSimd`](optimization.md). A module without vectors holds no SIMD instruction, so it also
runs where the engine has none.

At `O1` to `O3` the compiler also writes vector code by itself for simple loops over arrays: one that computes each element, adds them up,
finds the greatest, or looks for one. `Os` and `Oz` keep the small loop, because the other adds 150 to 200 bytes. For speed there too, set
`NetWasmManagedLoopVectorization`, and `NetWasmManagedConditionalLoopVectorization` for the searches, to `Enabled`.

| | .NET | Barebones |
| --- | --- | --- |
| `Vector64`, `Vector256`, `Vector512`, `Vector<T>` | Work, in software where the processor has none | Are not there |
| `System.Numerics`' `Vector2`, `Vector3`, `Vector4`, `Matrix4x4` | Work | Are not there |
| `Vector128.Exp`, `Sin`, `Log` and the like | Work | Are not there |
| `Vector128.NarrowWithSaturation` | Works | Is not there: `PackedSimd.ConvertNarrowingSaturateSigned` and `ConvertNarrowingSaturateUnsigned` are |
| `Vector128<char>`, `Vector128<bool>` | Throws when it runs | Does not compile. `Vector128<char>.IsSupported` is `false` |
| A lane that is not there, or `Vector128.Create` of a span that is too short | Throws | Traps |

### Adding to the library, or replacing it

When C# asks for an attribute that is missing, declare it in your project. C# looks for its own types, such as `int` or
`Delegate`, only in the library that declares `object`, so to add one of those, replace the library: start from
[its source](../src/NetWasm.Barebones), and set `NetWasmBarebonesSystemLibrary` to the path of your own assembly, or to
`None` when your project, or one it references, declares the System types. `nwc` implements a string's `Length` and indexer when the
assembly that declares `String` is named `NetWasm.CoreLib`, as the SDK's is.

### Libraries and packages

A project with `NetWasmBarebones` and `OutputType` `Library` is a library for other barebones projects. They reference the project, or
the package that `dotnet pack` makes of it.

An assembly that was built for .NET needs .NET's core library, so a barebones project can't use the ones in a package's `lib` folder. It
takes those in the package's folder `barebones` instead, where `dotnet pack` puts a barebones library, and its source generators as they
are. A package without that folder is an error, `NWSDK130`, that names the package. NuGet itself doesn't look into the folder, so one
package can serve both: give the .NET project an item that packs the other build. `dotnet pack` warns about an assembly outside `lib`,
which is meant here: add `NU5100` to the project's `NoWarn`.

```xml
<None Include="path/to/barebones/MyLibrary.dll" Pack="true" PackagePath="barebones" />
```

## A module or a component

`OutputType` chooses what the build makes:

| | `CoreModule` | `Component` |
| --- | --- | --- |
| What it is | A plain WebAssembly module | A WASI 0.3 component around the same module |
| What runs it | Any WebAssembly engine | A host that runs WASI 0.3 components, such as Wasmtime |
| How it reaches the system | The functions its host gives it, or [WASI Preview 1](#wasi-preview-1-in-a-module) | [WASI 0.3](#wasi-03-in-a-component): files, HTTP, clocks and the rest |
| A program that prints `42` | 186 bytes | 1,949 bytes |
| Template | `dotnet new netwasm-barebones` | `dotnet new netwasm-barebones --component` |

Take the module unless your host asks for a component or the program needs WASI 0.3: it is smaller and runs anywhere. Everything else on this page holds for both.

### WASI Preview 1 in a module

There is no `Console`, but a program can call WASI itself. In a plain module that is WASI Preview 1. The program imports the
function from the module `wasi_snapshot_preview1`, and exports `_start`, the function that WASI engines run:

```csharp
using System.Runtime.InteropServices;

public static unsafe class Program
{
    private struct Buffer { public byte* Data; public int Length; }

    [DllImport("wasi_snapshot_preview1", EntryPoint = "fd_write"), WasmImportLinkage]
    private static extern int Write(int file, Buffer* buffers, int count, int* written);

    [UnmanagedCallersOnly(EntryPoint = "_start")]
    public static void Start()
    {
        fixed (byte* text = "42\n"u8)
        {
            Buffer buffer;
            buffer.Data = text;
            buffer.Length = 3;
            int written;
            Write(1, &buffer, 1, &written);
        }
    }
}
```

It compiles to a module of 186 bytes, and any engine with WASI Preview 1 runs it:

```bash
dotnet publish -c Release -o publish
wasmtime run publish/Hello.wasm
```

Every function of WASI Preview 1 can be imported this way. A component cannot import them: it uses WASI 0.3. In projects that are
not barebones NetWasm makes the WASI calls, so there an import from WASI's modules does not compile (`NW1012`).

### WASI 0.3 in a component

`dotnet new netwasm-barebones --component -n Hello` creates a program that prints `42` through WASI 0.3:

```bash
dotnet publish -c Release -o publish
wasmtime run -Sp3 publish/Hello.wasm
```

`Program.cs` exports `run`, the function that a WASI host calls, under its full name:

```csharp
using System.Runtime.InteropServices;

public static class Program
{
    // What `wasmtime run -Sp3` calls. It returns 0 when it succeeded and 1 when it failed.
    [UnmanagedCallersOnly(EntryPoint = "wasi:cli/run@0.3.2#run")]
    public static int Run()
    {
        return Wasi.Write("42\n"u8) ? 0 : 1;
    }
}
```

`Wasi.cs` declares the functions of WASI that the program uses, and two methods over them: `Write` for standard output and `Read`
for standard input. It is your file, to change and add to. This program reads as well as writes:

```csharp
using System;
using System.Runtime.InteropServices;

public static class Program
{
    // Copies standard input to standard output in capitals.
    [UnmanagedCallersOnly(EntryPoint = "wasi:cli/run@0.3.2#run")]
    public static int Run()
    {
        Span<byte> buffer = stackalloc byte[4096];
        int length;
        while ((length = Wasi.Read(buffer)) > 0)
        {
            Span<byte> text = buffer[..length];
            foreach (ref byte character in text)
            {
                if (character >= 'a' && character <= 'z') character -= 32;
            }
            if (!Wasi.Write(text)) return 1;
        }
        return 0;
    }
}
```

`run` is plain code from top to bottom. A read or write that the host cannot finish at once returns -1, and the program then waits
for it by name, as `Wait` in `Wasi.cs` does. There is no scheduler and no `async`.

`dotnet run` starts nothing for a component, as in every component project: it says which host to use. With a `run.mjs` of your own
in the project it runs that. Components are `wasm32`: a `wasm64` one does not build (`NW1010`).

#### Importing more of WASI

A component imports a function from the interface that declares it, `package:name/interface@version`, with the parameters that the
component model's [canonical ABI](https://github.com/WebAssembly/component-model/blob/main/design/mvp/CanonicalABI.md) gives it.
WASI's interfaces are in [its repository](https://github.com/WebAssembly/WASI). This is `get-random-u64` of `wasi:random`:

```csharp
[DllImport("wasi:random/random@0.3.2", EntryPoint = "get-random-u64"), WasmImportLinkage]
private static extern ulong Random();
```

The component imports only what the program calls. The build names a function or interface that does not exist, one declared with
other parameters, and an import from anywhere else, such as `env` or `wasi_snapshot_preview1` (`NW1010`).

A function that returns a string or a list, such as `get-arguments`, asks the program for memory to put it in. The program exports
that as `cabi_realloc`. This one hands out a static buffer from start to end:

```csharp
private struct Buffer { public fixed byte Bytes[8192]; }
private static Buffer s_buffer;
private static uint s_used;

[UnmanagedCallersOnly(EntryPoint = "cabi_realloc")]
public static byte* Reallocate(byte* old, uint oldSize, uint alignment, uint size)
{
    uint start = (s_used + alignment - 1) / alignment * alignment;
    s_used = 8192 - checked(8192 - start - size); // Traps when the buffer is full.
    fixed (byte* memory = s_buffer.Bytes) return memory + start;
}
```

#### Another world, and HTTP

The build wraps the module in the `command` world. `NetWasmWorld` names another one that NetWasm brings, or one of the project's own
WIT files, as in [other component projects](wit-bindings.md), and the program exports what that world exports. A barebones project
gets no generated C# for a world.

[`samples/barebones-http`](../samples/barebones-http/Handler.cs) is an HTTP handler in one file, with `NetWasmWorld` set to
`service`. It answers each request with a line of text, in a component of 6,348 bytes:

```bash
dotnet publish -c Release -o publish
wasmtime serve -Sp3 -Scli publish/BarebonesHttp.wasm
```

A handler writes its body after it has returned the response, so it is exported in two parts: one starts the call, and the host calls
the other each time something the call waits for is done. Requests overlap, so what a call needs later is kept in the number the host
holds for it (`context-get-0`), not in a static field. For a handler that does more than answer, use the
[HTTP service template](http-services.md), where that is `await`.

## Memory

The stack takes the first 1 MiB and grows down to address 0, and static fields and string literals follow it. The module
declares only the pages those need, so a host that passes data by pointer adds pages of its own with `memory.grow` and
writes there:

```js
const { sum, memory } = instance.exports;
const address = memory.grow(1) * 65536;
new Int32Array(memory.buffer, address, 4).set([1, 2, 3, 4]);
sum(address, 4); // 10
```

With `NetWasmTarget=wasm64` addresses are 64-bit, and JavaScript passes them, and the page count, as `BigInt`.

A stack that runs out traps at its next access.

### The allocator

`new`, `Delete`, `NativeMemory.Alloc` and `NativeMemory.Free` call `malloc` and `free`, and so does a C library the program links:
there is one heap, and either side can free what the other allocated. C's `free` runs no C# destructor.

The functions are those of [emmalloc](https://github.com/emscripten-core/emscripten/blob/main/system/lib/emmalloc.c), a small and
fast allocator. It takes the memory after the static fields and grows it when it is full, and leaves pages that the host added
alone. A program that never calls `malloc` holds none of it.

In a Debug build, `free` also fills the memory with the byte `0xDD`. A program that goes on using a deleted object then reads values
that stand out, such as -572662307 from an `int` field, instead of the old ones. The first few bytes may differ, because the
allocator keeps its own list there. `NetWasmOverwriteFreedMemory` turns this on or off by hand.

To use another allocator, link an archive that defines `malloc` and `free`, or write the two in C#, here over a class `Pool` of your own.
A Debug build does not overwrite what such an allocator frees.

```csharp
[UnmanagedCallersOnly(EntryPoint = "malloc")]
public static void* Allocate(nuint size) => Pool.Take(size);

[UnmanagedCallersOnly(EntryPoint = "free")]
public static void Release(void* memory) => Pool.Return(memory);
```

`malloc` returns an address that is a multiple of 8, or null when there is no memory left. The program or one library has to define both.

## Function pointers

A function pointer calls a method of the program: `&Method` takes the address of one marked `[UnmanagedCallersOnly]`, with or
without a name, and `delegate* unmanaged<...>` calls it, or a function of a linked library.

```csharp
[UnmanagedCallersOnly]
private static int Twice(int value) => value * 2;

[UnmanagedCallersOnly(EntryPoint = "run")]
public static int Run(int input)
{
    delegate* unmanaged<int, int> call = &Twice;
    return call(input);
}
```

The module keeps the methods whose address the program takes in a table it does not export, so a pointer means nothing to the
host. A call through a null pointer, or through one of another signature, traps.

## Linking a C library

A program can link static `.a` archives, compiled for WebAssembly by clang, Emscripten or another LLVM compiler. Name each as a
`NativeLibrary` item, and call its functions with `[DllImport]`:

```xml
<ItemGroup>
  <NativeLibrary Include="native/libsample.a" NetWasmLibraryName="sample" WasmTarget="wasm32" />
</ItemGroup>
```

```csharp
[DllImport("sample", EntryPoint = "native_add")]
private static extern int NativeAdd(int left, int right);
```

The module takes only what the program uses of the library, and `wasm-opt` optimizes the two together, so a small C function can
cost no more than a C# one. A module that calls a library starts with 1 MiB of memory or more, for the stack. They share one
memory, one stack and one function table: a pointer to a C# `struct`, a `stackalloc` block or an `[UnmanagedCallersOnly]` method means the
same in C, and C calls a named `[UnmanagedCallersOnly]` method as an `extern` function.

NetWasm adds no C library of its own beyond the functions that [`Math`](#mathematics-and-bits) calls, so `printf` needs an archive that defines it, as
another `NativeLibrary` item. `malloc` and `free` are [the ones C# uses](#the-allocator). The build names each function that nothing defines, and each that C declares with
other parameters than the program. A function the C code imports from the host, with `import_module` and `import_name`, stays an
import of the module.

## Debug and release

`NetWasmOptimization` works as in any project: `O0` in Debug, `Oz` in Release, and `O3` for speed. `nwc` optimizes the
finished module itself, so there is no later step. The settings that configure the runtime, such as the garbage collector, stack
traces and code splitting, do not apply.

Barebones builds keep no compiled units between builds, so `nwc` checks and compiles the whole program every time.

## Settings and errors

| Setting | Default | Meaning |
| --- | --- | --- |
| `NetWasmBarebones` | `false` | Compile a program without a runtime. With `OutputType` `CoreModule` it builds a module, with `Component` a WASI 0.3 component, with `Library` a library for barebones projects. |
| `NetWasmWorld` | `command` | The WIT world of a component. |
| `NetWasmBarebonesSystemLibrary` | the SDK's own | The path of the System library to compile against, or `None` when the project or one it references declares the System types. |
| `NetWasmOverwriteFreedMemory` | `true` in Debug, `false` otherwise | [`free` overwrites](#the-allocator) the memory it frees, so that using a deleted object shows. |

| Code | Cause |
| --- | --- |
| `NW1028` | The program uses something this page says does not compile. The error names each site. |
| `NW1033` | A warning: a class has a `Delete()` method of its own, which C# calls instead of the one that frees the object. |
| `NW1012` | A linked library does not define a function the program calls, defines it with other parameters, or uses one that nothing defines. Or the program and its libraries define only one of `malloc` and `free`. |
| `NW1010` | A component imports or exports a function that its world does not have or that has other parameters, imports from a module that no component can have, or is built for `wasm64`. |
| `NWSDK103` | `dotnet run` in a component project without a `run.mjs`: a WASI 0.3 host runs a component. |
| `NWSDK119` | `OutputType` is not `CoreModule`, `Component` or `Library`. |
| `NWSDK120` | The file `NetWasmBarebonesSystemLibrary` names does not exist. |
| `NWSDK121` | `dotnet run` found no `run.mjs` in the folder of a project that builds a module. |
| `NWSDK122` | A `NativeLibrary` item has no `NetWasmLibraryName`, or its archive does not exist. |
| `NWSDK130` | A package has no build for barebones projects. See [Libraries and packages](#libraries-and-packages). |

`nwc` takes the same switch as `-barebones+`, with `-target:library` and the System library as a reference, and each archive as
`-nativearchive:<name>=<path>`. `nwc componentize` makes the component, with `-coremodule:`, `-wit:` and `-world:`.

## Size beside Rust's `no_std` and C++

A barebones module holds the program and nothing else, so its size is that of the code. These are seven programs written the
same way in C#, in `no_std` Rust and in C++ without its standard library. `Add` adds two numbers, `Points` adds up structs in a
loop, `Text` tests a string for null, and `Bytes` computes a CRC-32 and parses a list of integers, both over bytes the host puts
in memory. `List` makes a linked list with `new` and frees each node with `Delete`, where Rust has a `Box` and C++ has `new` and
`delete`. All three bring the same emmalloc. `Console` prints `42` [through WASI Preview 1](#wasi-preview-1-in-a-module), and
`Component` prints it as a [WASI 0.3 component](#wasi-03-in-a-component).

| Program | C# | Rust | Rust, then `wasm-opt` | C++ | C++, then `wasm-opt` |
| --- | ---: | ---: | ---: | ---: | ---: |
| `Add` | 55 B | 55 B | 55 B | 62 B | 55 B |
| `Points` | 81 B | 76 B | 76 B | 83 B | 76 B |
| `Text` | 58 B | 58 B | 58 B | 65 B | 58 B |
| `Bytes` | 334 B | 352 B | 322 B | 354 B | 329 B |
| `List` | 2,171 B | 2,695 B | 2,137 B | 2,638 B | 2,093 B |
| `Console` | 186 B | 196 B | 182 B | 203 B | 178 B |
| `Component` | 1,949 B | 2,004 B | 1,922 B | 1,997 B | 1,904 B |

With gzip, which adds a header that makes a module this small larger:

| Program | C# | Rust | Rust, then `wasm-opt` | C++ | C++, then `wasm-opt` |
| --- | ---: | ---: | ---: | ---: | ---: |
| `Add` | 74 B | 75 B | 75 B | 79 B | 74 B |
| `Points` | 94 B | 91 B | 91 B | 98 B | 91 B |
| `Text` | 78 B | 78 B | 78 B | 83 B | 78 B |
| `Bytes` | 266 B | 273 B | 261 B | 276 B | 263 B |
| `List` | 1,138 B | 1,313 B | 1,125 B | 1,281 B | 1,124 B |
| `Console` | 177 B | 178 B | 174 B | 180 B | 168 B |
| `Component` | 880 B | 898 B | 857 B | 885 B | 846 B |

The C# modules are what an ordinary Release publish writes. `nwc` runs Binaryen's `wasm-opt` itself. `rustc` does not, and
`clang++` does when it finds one on the `PATH`, so both languages have a column without that step and one with it. Each Rust and
C++ figure is the smaller of optimizing for `z` and for `s`.

In `Points`, all three compilers replace the loop with a formula, and LLVM simplifies its last step further. C#'s `int`
arithmetic wraps unless the code asks for `checked`, so the C++ programs are compiled with `-fwrapv`. All versions of `Bytes` read
through raw pointers. Most of `List` is the allocator. In the Rust and C++ modules, 32 of its bytes are a name for Emscripten that
the allocator's archive asks the linker to export. About 1,100 bytes of `Component` are the component around the module: the names
and types of what it imports and exports.

<details>
<summary>The programs and how they were measured</summary>

The sizes are from Rust 1.101.0, the `clang++` 24 of Emscripten 6.0.7 and Binaryen version 132, with `gzip -9 -n`. Each Rust or C++
program is one file:

```sh
rustup toolchain install 1.101.0 --profile minimal --target wasm32-unknown-unknown
rustc +1.101.0 --target wasm32-unknown-unknown --crate-type cdylib --edition 2024 \
  -C opt-level=z -C lto=fat -C codegen-units=1 -C panic=abort -C strip=symbols \
  -o points.wasm points.rs

clang++ --no-wasm-opt --target=wasm32-unknown-unknown -Oz -flto -fwrapv \
  -fno-exceptions -fno-rtti -nostdlib -Wl,--no-entry -Wl,--strip-all \
  -o points.wasm points.cpp
llvm-strip --strip-all points.wasm

wasm-opt -Oz --converge \
  --enable-bulk-memory --enable-bulk-memory-opt --enable-call-indirect-overlong \
  --enable-nontrapping-float-to-int --enable-sign-ext --enable-mutable-globals \
  --enable-multivalue --enable-reference-types \
  points.wasm -o points-opt.wasm
```

Each C# program is the `Program.cs` of a project that `dotnet new netwasm-barebones` creates, published with
`dotnet publish -c Release`. `Console` and `Component` are the two programs above that print `42`. In Rust and C++ they declare the
same imports and make the same calls, and `wasm-tools` wraps `Component` and strips it, as the C# build does.

`Add`:

```csharp
using System.Runtime.InteropServices;

public static class Program
{
    [UnmanagedCallersOnly(EntryPoint = "add")]
    public static int Add(int left, int right) => left + right;
}
```

```rust
#![no_std]
#[panic_handler]
fn panic(_: &core::panic::PanicInfo) -> ! { core::arch::wasm32::unreachable() }
#[unsafe(no_mangle)]
pub extern "C" fn add(left: i32, right: i32) -> i32 { left.wrapping_add(right) }
```

```cpp
extern "C" __attribute__((export_name("add"))) int add(int left, int right) { return left + right; }
```

`Points`:

```csharp
using System.Runtime.InteropServices;

public struct Point
{
    public int X;
    public int Y;
}

public static class Program
{
    [UnmanagedCallersOnly(EntryPoint = "sum")]
    public static int Sum(int count)
    {
        Point total = default;
        for (int i = 0; i < count; i++)
        {
            Point step;
            step.X = i;
            step.Y = i * 2;
            total = Plus(total, step);
        }

        return total.X + total.Y;
    }

    private static Point Plus(Point left, Point right)
    {
        Point sum;
        sum.X = left.X + right.X;
        sum.Y = left.Y + right.Y;
        return sum;
    }
}
```

```rust
#![no_std]
#[panic_handler]
fn panic(_: &core::panic::PanicInfo) -> ! { core::arch::wasm32::unreachable() }
#[derive(Clone, Copy)]
struct Point { x: i32, y: i32 }
fn plus(l: Point, r: Point) -> Point { Point { x: l.x.wrapping_add(r.x), y: l.y.wrapping_add(r.y) } }
#[unsafe(no_mangle)]
pub extern "C" fn sum(count: i32) -> i32 {
    let mut total = Point { x: 0, y: 0 };
    let mut i = 0;
    while i < count { total = plus(total, Point { x: i, y: i.wrapping_mul(2) }); i += 1; }
    total.x.wrapping_add(total.y)
}
```

```cpp
struct Point { int x, y; };
static Point plus(Point left, Point right) { return {left.x + right.x, left.y + right.y}; }
extern "C" __attribute__((export_name("sum"))) int sum(int count) {
    Point total{};
    for (int i = 0; i < count; i++) total = plus(total, {i, i * 2});
    return total.x + total.y;
}
```

`Text`:

```csharp
using System.Runtime.InteropServices;

public static class Program
{
    [UnmanagedCallersOnly(EntryPoint = "hastext")]
    public static int HasText(int pick)
    {
        string text = pick > 0 ? "hello" : null;
        return text != null ? 1 : 0;
    }
}
```

```rust
#![no_std]
#[panic_handler]
fn panic(_: &core::panic::PanicInfo) -> ! { core::arch::wasm32::unreachable() }
#[unsafe(no_mangle)]
pub extern "C" fn hastext(pick: i32) -> bool {
    let text: Option<&'static str> = if pick > 0 { Some("hello") } else { None };
    text.is_some()
}
```

```cpp
extern "C" __attribute__((export_name("hastext"))) int hastext(int pick) {
    const char* text = pick > 0 ? "hello" : nullptr;
    return text != nullptr;
}
```

`Bytes`:

```csharp
// Work over bytes the host puts in memory: a CRC-32, and the sum of comma-separated integers, which is int.MinValue when one is malformed.
using System.Runtime.InteropServices;

public static unsafe class Program
{
    [UnmanagedCallersOnly(EntryPoint = "crc32")]
    public static uint Crc32(byte* data, int length)
    {
        uint crc = 0xFFFFFFFF;
        for (int i = 0; i < length; i++)
        {
            crc ^= data[i];
            for (int bit = 0; bit < 8; bit++) crc = (crc >> 1) ^ (0xEDB88320 & (0 - (crc & 1)));
        }

        return ~crc;
    }

    [UnmanagedCallersOnly(EntryPoint = "total")]
    public static int Total(byte* text, int length)
    {
        int total = 0;
        int at = 0;
        while (true)
        {
            bool negative = at < length && text[at] == '-';
            if (negative) at++;
            int start = at;
            int value = 0;
            while (at < length && IsDigit(text[at]))
            {
                value = value * 10 + (text[at] - '0');
                at++;
            }

            if (at == start) return int.MinValue;
            total += negative ? -value : value;
            if (at == length) return total;
            if (text[at] != ',') return int.MinValue;
            at++;
        }
    }

    private static bool IsDigit(byte character) => character >= '0' && character <= '9';
}
```

```rust
#![no_std]
#[panic_handler]
fn panic(_: &core::panic::PanicInfo) -> ! { core::arch::wasm32::unreachable() }

#[unsafe(no_mangle)]
pub unsafe extern "C" fn crc32(data: *const u8, length: i32) -> u32 {
    let mut crc = 0xFFFF_FFFFu32;
    let mut i = 0;
    while i < length {
        crc ^= unsafe { *data.offset(i as isize) } as u32;
        for _ in 0..8 { crc = (crc >> 1) ^ (0xEDB8_8320 & 0u32.wrapping_sub(crc & 1)); }
        i += 1;
    }
    !crc
}

#[unsafe(no_mangle)]
pub unsafe extern "C" fn total(text: *const u8, length: i32) -> i32 {
    let byte = |at: i32| unsafe { *text.offset(at as isize) };
    let mut total = 0i32;
    let mut at = 0;
    loop {
        let negative = at < length && byte(at) == b'-';
        if negative { at += 1; }
        let start = at;
        let mut value = 0i32;
        while at < length && is_digit(byte(at)) {
            value = value.wrapping_mul(10).wrapping_add((byte(at) - b'0') as i32);
            at += 1;
        }
        if at == start { return i32::MIN; }
        total = total.wrapping_add(if negative { value.wrapping_neg() } else { value });
        if at == length { return total; }
        if byte(at) != b',' { return i32::MIN; }
        at += 1;
    }
}

fn is_digit(character: u8) -> bool { character >= b'0' && character <= b'9' }
```

```cpp
#include <stdint.h>
extern "C" __attribute__((export_name("crc32"))) uint32_t crc32(const uint8_t* data, int length) {
    uint32_t crc = 0xFFFFFFFF;
    for (int i = 0; i < length; i++) {
        crc ^= data[i];
        for (int bit = 0; bit < 8; bit++) crc = (crc >> 1) ^ (0xEDB88320 & (0 - (crc & 1)));
    }
    return ~crc;
}
static bool is_digit(uint8_t character) { return character >= '0' && character <= '9'; }
extern "C" __attribute__((export_name("total"))) int total(const uint8_t* text, int length) {
    int total = 0, at = 0;
    while (true) {
        bool negative = at < length && text[at] == '-';
        if (negative) at++;
        int start = at, value = 0;
        while (at < length && is_digit(text[at])) {
            value = value * 10 + (text[at] - '0');
            at++;
        }
        if (at == start) return INT32_MIN;
        total += negative ? -value : value;
        if (at == length) return total;
        if (text[at] != ',') return INT32_MIN;
        at++;
    }
}
```

`List`. Rust and C++ link the archive that C# gets its `malloc` and `free` from: `rustc` with
`-C link-arg=libnetwasm-emscripten-allocator.a`, and `clang++` with the file's name after `list.cpp`. It is in the package
`NetWasm.Runtime.Pack`, in the folder `runtime/wasm32`:

```csharp
using System.Runtime.InteropServices;

public sealed class Node
{
    public int Value;
    public Node Next;
}

public static class Program
{
    [UnmanagedCallersOnly(EntryPoint = "list")]
    public static int List(int count)
    {
        Node first = null;
        for (int i = 0; i < count; i++)
        {
            first = new Node { Value = i, Next = first };
        }

        int total = 0;
        while (first != null)
        {
            Node node = first;
            total = total * 31 + node.Value;
            first = node.Next;
            node.Delete();
        }

        return total;
    }
}
```

```rust
#![no_std]
extern crate alloc;
use core::alloc::{GlobalAlloc, Layout};
unsafe extern "C" { fn malloc(size: usize) -> *mut u8; fn free(memory: *mut u8); }
struct Emmalloc;
unsafe impl GlobalAlloc for Emmalloc {
    unsafe fn alloc(&self, layout: Layout) -> *mut u8 { unsafe { malloc(layout.size()) } }
    unsafe fn dealloc(&self, memory: *mut u8, _: Layout) { unsafe { free(memory) } }
}
#[global_allocator]
static ALLOCATOR: Emmalloc = Emmalloc;
use alloc::boxed::Box;
#[panic_handler]
fn panic(_: &core::panic::PanicInfo) -> ! { core::arch::wasm32::unreachable() }
struct Node { value: i32, next: Option<Box<Node>> }
#[unsafe(no_mangle)]
pub extern "C" fn list(count: i32) -> i32 {
    let mut first: Option<Box<Node>> = None;
    let mut i = 0;
    while i < count { first = Some(Box::new(Node { value: i, next: first })); i += 1; }
    let mut total = 0i32;
    while let Some(node) = first {
        total = total.wrapping_mul(31).wrapping_add(node.value);
        first = node.next;
    }
    total
}
```

```cpp
#include <stddef.h>
extern "C" void* malloc(size_t size);
extern "C" void free(void* memory);
void* operator new(size_t size) { return malloc(size); }
void operator delete(void* memory) noexcept { free(memory); }
void operator delete(void* memory, size_t) noexcept { free(memory); }
struct Node { int value; Node* next; };
extern "C" __attribute__((export_name("list"))) int list(int count) {
    Node* first = nullptr;
    for (int i = 0; i < count; i++) first = new Node{i, first};
    int total = 0;
    while (first != nullptr) {
        Node* node = first;
        total = total * 31 + node->value;
        first = node->next;
        delete node;
    }
    return total;
}
```

`Console` in Rust and in C++:

```rust
#![no_std]
#[panic_handler]
fn panic(_: &core::panic::PanicInfo) -> ! { core::arch::wasm32::unreachable() }
#[repr(C)]
struct Buffer { data: *const u8, length: i32 }
#[link(wasm_import_module = "wasi_snapshot_preview1")]
unsafe extern "C" { fn fd_write(file: i32, buffers: *const Buffer, count: i32, written: *mut i32) -> i32; }
#[unsafe(no_mangle)]
pub extern "C" fn _start() {
    let buffer = Buffer { data: b"42\n".as_ptr(), length: 3 };
    let mut written = 0;
    unsafe { fd_write(1, &buffer, 1, &mut written); }
}
```

```cpp
struct Buffer { const char* data; int length; };
extern "C" __attribute__((import_module("wasi_snapshot_preview1"), import_name("fd_write")))
int fd_write(int file, const Buffer* buffers, int count, int* written);
extern "C" __attribute__((export_name("_start"))) void start() {
    Buffer buffer{"42\n", 3};
    int written;
    fd_write(1, &buffer, 1, &written);
}
```

</details>
