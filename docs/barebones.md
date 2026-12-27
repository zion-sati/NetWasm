# Barebones C#

A barebones program is C# with no core library, no garbage collector and no exceptions: C#'s answer to Rust's `no_std`.
A module that adds two numbers is 55 bytes, and any WebAssembly engine runs it, with or without WASI.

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

No optimization level turns barebones on, because such a program behaves differently from .NET. This page lists every
difference.

## How it differs from .NET

| C# | .NET | Barebones |
| --- | --- | --- |
| Using a null reference | Throws `NullReferenceException` | Traps (`unreachable`): the instance stops |
| An index outside a string | Throws `IndexOutOfRangeException` | Traps |
| Running out of stack | Ends the process | Traps |
| Overflow in `checked` code | Throws `OverflowException` | Traps |
| `Value` of a null `int?` | Throws `InvalidOperationException` | Traps |
| Integer division by zero, and the smallest integer divided by -1 | Throws `DivideByZeroException` or `OverflowException` | Traps |
| A cast to a class the object is not | Throws `InvalidCastException` | Traps |
| A static constructor that fails | Throws the constructor's own exception, now and at every later use | Traps at the first use |
| `new` of a class or an array, a `params` array | Makes an object on the heap | Does not compile (`NW1028`) |
| A lambda, local function or method group used as a delegate, and the variables it captures | Makes an object | Does not compile |
| A value type converted to `object` or an interface | Boxes it | Does not compile, unless the box is only the receiver of one call, which takes the value itself |
| `+` or `$"..."` on strings, and any library call that makes an object | Makes a string or object | Does not compile |
| `foreach` over an enumerator that is a class, an iterator (`yield`), an `async` method | Makes an object | Does not compile |
| `throw` | Throws | Does not compile (`NW1028`) |
| `try`, `catch`, `catch when`, `finally` | Handle an exception | Do not compile (`NW1028`) |
| `using`, `lock`, `foreach` over a disposable enumerator | Clean up when an exception passes | Do not compile (`NW1028`): C# writes a `finally` for each |

A trap cannot be caught in C#. The host sees it: JavaScript gets a `WebAssembly.RuntimeError`, and Wasmtime ends the call
with an error. Create a new instance after a trap: the old one keeps whatever state it stopped in, such as a static
constructor that ran half way.

A read or write through a null pointer (`*(int*)null`) is undefined in C#, and as in any NetWasm program it reads or
writes the start of memory.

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

What such a function throws passes through the program to the host's own call.

### Printing to the console

There is no `Console`, but a program can call WASI itself. It imports the function from the module
`wasi_snapshot_preview1`, and exports `_start`, the function that WASI engines run:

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
        byte* text = stackalloc byte[] { (byte)'4', (byte)'2', (byte)'\n' };
        Buffer buffer;
        buffer.Data = text;
        buffer.Length = 3;
        int written;
        Write(1, &buffer, 1, &written);
    }
}
```

It compiles to a module of 241 bytes, and any engine with WASI Preview 1 runs it:

```bash
dotnet publish -c Release -o publish
wasmtime run publish/Hello.wasm
```

Every function of WASI Preview 1 can be imported this way. WASI 0.3 works with components, which a barebones program is not.
In other projects NetWasm makes the WASI calls, so there an import from WASI's modules does not compile (`NW1012`).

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

### Linking a C library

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

NetWasm adds no C library of its own, so `malloc` or `printf` needs an archive that defines it, as another `NativeLibrary`
item. The build names each function that nothing defines, and each that C declares with other parameters than the program. A
function the C code imports from the host, with `import_module` and `import_name`, stays an import of the module.

### Memory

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

### What needs a runtime

| C# | .NET | Barebones |
| --- | --- | --- |
| `Main` | Starts the program | Does not compile: the host calls the entry points |
| `[DllImport]` without `[WasmImportLinkage]` | Calls a native library, or throws `DllNotFoundException` | Calls a library the program [links](#linking-a-c-library); does not compile when it links none of that name |
| `[JSImport]`, `[JSExport]`, a WIT world | Reach a NetWasm host or a component | Do not compile |
| `typeof`, `GetType()` | Give a `Type` object | Do not compile |
| `delegate* unmanaged` | Calls any native function | Calls the program's own `[UnmanagedCallersOnly]` methods and the functions of its linked libraries |
| A module initializer | Runs before the module's first use | Runs when the host instantiates the module |

## The System library

C# itself needs some types: `int`, `string`, `Attribute`. The SDK brings a System library of only those, with the integer types'
`MinValue` and `MaxValue`, the attributes that
import, export and lay out what crosses the module's edge (`UnmanagedCallersOnly`, `DllImport`, `WasmImportLinkage`,
`StructLayout`, `FieldOffset`), the calling conventions of function pointers, `Nullable<T>`, `MethodImpl`, and what C# asks for when a program uses `init`, `volatile`, `in`, `fixed`,
extension methods or the `unmanaged` constraint. There is no `Math`, `Span<T>` or `Console`.

When C# asks for an attribute that is missing, declare it in your project. C# looks for its own types, such as `int` or
`IDisposable`, only in the library that declares `object`, so to add one of those, replace the library: start from
[its source](../src/NetWasm.Barebones/System.cs), and set `NetWasmBarebonesSystemLibrary` to the path of your own assembly, or to
`None` when your project, or one it references, declares the System types. `nwc` implements a string's `Length` and indexer when the
assembly that declares `String` is named `NetWasm.CoreLib`, as the SDK's is.

A project with `NetWasmBarebones` and `OutputType` `Library` is a library for other barebones projects. A package built for .NET
does not work in one: it needs .NET's core library.

## What to use instead of the heap

Structs, `stackalloc`, pointers, `static` fields and string literals need no heap: literals are static data. A generic
method constrained to an interface (`static int Area<T>(T shape) where T : IShape`) calls a struct's method without a
box, and a `foreach` over an enumerator that is a struct makes no object. For memory whose size is only known at run
time, manage a region of the module's memory through pointers.

## What the error says

`nwc` checks the whole program before it compiles any of it, and one error names every site: the method, the source line
(the IL offset when the assembly has no symbols) and the construct. An object C# makes without a `new` is named by what
makes it, such as a closure or a delegate. One made inside the System library is reported at your call that reaches it. The check reads the program as the dev build does, so
a program that compiles at one optimization level compiles at all of them.

Code that no entry point reaches is not compiled, so it is not an error.

The C# compiler reports some of these first, as a type or member the System library does not have: `CS0518` or `CS0656` for
joining strings, for instance.

## Size beside Rust's `no_std`

A barebones module holds the program and nothing else, so its size is that of the code. These are four programs written the
same way in C# and in `no_std` Rust. `Add` adds two numbers, `Points` adds up structs in a loop, `Text` tests a string for
null, and `Bytes` computes a CRC-32 and parses a list of integers, both over bytes the host puts in memory.

| Program | C# | Rust | Rust, then `wasm-opt` | C#, gzip | Rust, gzip | Rust, then `wasm-opt`, gzip |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| `Add` | 55 B | 55 B | 55 B | 74 B | 75 B | 75 B |
| `Points` | 81 B | 76 B | 76 B | 94 B | 91 B | 91 B |
| `Text` | 58 B | 58 B | 58 B | 78 B | 78 B | 78 B |
| `Bytes` | 341 B | 344 B | 326 B | 273 B | 271 B | 263 B |

The C# modules are what an ordinary Release publish writes. `nwc` runs Binaryen's `wasm-opt` itself, and `rustc` does not, so
the third column adds that step by hand. Each Rust figure is the smaller of `opt-level` `z` and `s`: `s` for `Bytes`, `z` for
`Points`. gzip adds a header, which makes a module this small larger.

In `Points`, both compilers replace the loop with a formula, and LLVM simplifies its last step further. Nothing in these
programs needs a check: C#'s `int` arithmetic wraps unless the code asks for `checked`, and both versions of `Bytes` read
through raw pointers.

The [program that prints `42`](#printing-to-the-console) through WASI is 241 bytes in C#. Written the same way in Rust it is 220,
and 205 after `wasm-opt`: C# clears a `stackalloc` block before filling it.

<details>
<summary>The programs and how they were measured</summary>

The sizes are from Rust 1.100.0 and Binaryen version 132, with `gzip -9 -n`. Each Rust program is one file:

```sh
rustup toolchain install 1.100.0 --profile minimal --target wasm32-unknown-unknown
rustc +1.100.0 --target wasm32-unknown-unknown --crate-type cdylib --edition 2024 \
  -C opt-level=z -C lto=fat -C codegen-units=1 -C panic=abort -C strip=symbols \
  -o points.wasm points.rs
wasm-opt -Oz --converge \
  --enable-bulk-memory --enable-bulk-memory-opt --enable-call-indirect-overlong \
  --enable-nontrapping-float-to-int --enable-sign-ext --enable-mutable-globals \
  --enable-multivalue --enable-reference-types \
  points.wasm -o points-opt.wasm
```

Each C# program is the `Program.cs` of a project that `dotnet new netwasm-barebones` creates, published with
`dotnet publish -c Release`.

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

`Text`:

```csharp
using System.Runtime.InteropServices;

public static class Program
{
    [UnmanagedCallersOnly(EntryPoint = "hastext")]
    public static int HasText(int pick)
    {
        string text = pick > 0 ? "hello" : null;
        return (object)text != null ? 1 : 0;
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

</details>

## Debug and release

`NetWasmOptimization` works as in any project: `O0` in Debug, `Oz` in Release, and `O3` for speed. `nwc` optimizes the
finished module itself, so there is no later step. The settings that configure the runtime, such as the garbage collector, stack
traces and code splitting, do not apply.

Barebones builds keep no compiled units between builds, so `nwc` checks and compiles the whole program every time.

## Settings and errors

| Setting | Default | Meaning |
| --- | --- | --- |
| `NetWasmBarebones` | `false` | Compile a program without a runtime. With `OutputType` `CoreModule` it builds a module, with `Library` a library for barebones projects. |
| `NetWasmBarebonesSystemLibrary` | the SDK's own | The path of the System library to compile against, or `None` when the project or one it references declares the System types. |

| Code | Cause |
| --- | --- |
| `NW1028` | The program uses something this page says does not compile. The error names each site. |
| `NW1012` | A linked library does not define a function the program calls, defines it with other parameters, or uses one that nothing defines. |
| `NWSDK119` | `OutputType` is not `CoreModule` or `Library`. |
| `NWSDK120` | The file `NetWasmBarebonesSystemLibrary` names does not exist. |
| `NWSDK121` | `dotnet run` found no `run.mjs` in the project's folder. |
| `NWSDK122` | A `NativeLibrary` item has no `NetWasmLibraryName`, or its archive does not exist. |

`nwc` takes the same switch as `-barebones+`, with `-target:library` and the System library as a reference, and each archive as
`-nativearchive:<name>=<path>`.
