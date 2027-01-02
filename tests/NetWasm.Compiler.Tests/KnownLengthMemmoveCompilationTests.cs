// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// A copy whose length the code fixes copies as desktop .NET does at every level: spans of bytes, chars, ints, longs and
// 16-byte structs of each count around the chunk sizes, copies within one array that overlap either way, a literal's
// TryCopyTo and CopyTo, Buffer.MemoryCopy, and a length that a parameter decides. Where the speed levels inline small
// blocks, every one of 0 or 4 to 128 bytes copies with no call to Memmove; 1 to 3 bytes, more than 128 and a length a
// parameter decides keep the call. Read from address 0, a copy of 2 bytes throws, as Memmove's first byte does, and one
// of 8 or 32 bytes does not, as Memmove's unaligned reads check nothing (where desktop .NET throws for all three); so at
// every level. A copy into a stackalloc buffer counts too: the stackalloc ahead of it in its block hid the copy's count.
// So does a literal's span: AsSpan's test of the literal for null hid the span's length. So does a literal's TryCopyTo
// into an array: the literal is pushed ahead of the array's null test, and stored after it.
public sealed class KnownLengthMemmoveCompilationTests
{
    private static readonly (string Name, int Size, int[] Counts)[] Elements =
    [
        ("byte", 1, [0, 1, 2, 3, 4, 5, 7, 8, 9, 15, 16, 17, 31, 32, 33, 63, 64, 65, 100, 127, 128, 129, 200]),
        ("char", 2, [0, 1, 2, 3, 4, 8, 16, 17, 32, 33, 63, 64, 65, 100]),
        ("int", 4, [0, 1, 2, 4, 8, 16, 17, 32, 33, 40]),
        ("long", 8, [0, 1, 2, 4, 8, 15, 16, 17, 20]),
        ("Pair", 16, [0, 1, 2, 4, 8, 9]),
    ];

    private static readonly int[] Overlaps = [4, 16, 33, 64, 128];

    private static readonly int[] Shifts = [1, 5];

    private static readonly string[] Literals =
        ["", "a", "ab", "true", "abcdefgh", new string('x', 63) + "y", new string('x', 64) + "y"];

    private static readonly int[] MemoryCopies = [2, 16, 100, 128, 129];

    private static readonly int[] NullReads = [2, 8, 32];

    private static readonly int[] StackCopies = [0, 4, 16, 64, 128, 129];

    [Theory]
    [InlineData(FinalWasmOptimization.O0, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O1, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.Oz, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm64)]
    public void CopiesAsDesktopDoesAndInlinesKnownLengths(FinalWasmOptimization optimization, WasmTarget target)
    {
        var methods = new StringBuilder();
        var checks = new StringBuilder();
        // Each method's name, and whether its copy has a length of 0 or 4 to 128 bytes the code fixes; null where the
        // length is a struct's size, which only layout decides, or a literal's behind a branch the rule cannot see past.
        var shapes = new Dictionary<string, bool?>(StringComparer.Ordinal);
        var numbered = 0;
        void Add(string name, string body, int expected, bool? known)
        {
            methods.AppendLine(CultureInfo.InvariantCulture,
                $"[MethodImpl(MethodImplOptions.NoInlining)] public static int {name}() {{ {body} }}");
            checks.AppendLine(CultureInfo.InvariantCulture, $"if ({name}() != {expected}) return -{++numbered};");
            shapes.Add(name, known);
        }
        foreach (var (name, size, counts) in Elements)
        {
            foreach (var count in counts)
            {
                Add($"Copy_{name}_{count}",
                    $"var source = Make<{name}>({count + 3}, 3); var destination = Make<{name}>({count + 8}, 5); " +
                    $"source.AsSpan(0, {count}).CopyTo(destination); return Hash(destination);",
                    name switch
                    {
                        "byte" => Copy<byte>(count),
                        "char" => Copy<char>(count),
                        "int" => Copy<int>(count),
                        "long" => Copy<long>(count),
                        _ => Copy<Pair>(count),
                    },
                    size == 16 ? null : Inlines(count * size));
            }
        }
        foreach (var length in Overlaps)
        {
            foreach (var shift in Shifts)
            {
                Add($"Forward_{length}_{shift}",
                    $"var a = Make<byte>(300, 3); a.AsSpan(0, {length}).CopyTo(a.AsSpan({shift})); return Hash(a);",
                    Forward(length, shift), true);
                Add($"Backward_{length}_{shift}",
                    $"var a = Make<byte>(300, 3); a.AsSpan({shift}, {length}).CopyTo(a); return Hash(a);",
                    Backward(length, shift), true);
            }
        }
        for (var literal = 0; literal < Literals.Length; literal++)
        {
            var text = Literals[literal];
            var quoted = "\"" + text + "\"";
            Add($"Try_{literal}",
                $"var d = Make<char>(80, 5); var copied = {quoted}.TryCopyTo(d); return Hash(d) * 2 + (copied ? 1 : 0);",
                TryCopy(text, 80), Inlines(text.Length * 2));
            Add($"Short_{literal}",
                $"var d = Make<char>(2, 5); var copied = {quoted}.TryCopyTo(d); return Hash(d) * 2 + (copied ? 1 : 0);",
                TryCopy(text, 2), Inlines(text.Length * 2));
            Add($"Span_{literal}",
                $"var d = Make<char>(80, 5); {quoted}.AsSpan().CopyTo(d); return Hash(d);",
                SpanCopy(text), Inlines(text.Length * 2));
            // Into a span the caller passes, as a TryFormat writes a literal.
            methods.AppendLine(CultureInfo.InvariantCulture,
                $"[MethodImpl(MethodImplOptions.NoInlining)] public static bool TryInto_{literal}(Span<char> d) => {quoted}.TryCopyTo(d);");
            methods.AppendLine(CultureInfo.InvariantCulture,
                $"[MethodImpl(MethodImplOptions.NoInlining)] public static void CopyInto_{literal}(Span<char> d) => {quoted}.CopyTo(d);");
            Add($"Into_{literal}",
                $"var d = Make<char>(80, 5); var s = Make<char>(2, 5); var copied = TryInto_{literal}(d); " +
                $"var fits = TryInto_{literal}(s); CopyInto_{literal}(d.AsSpan(1)); " +
                "return Hash(d) * 4 + Hash(s) * 2 + (copied ? 1 : 0) + (fits ? 2 : 0);",
                Into(text), null);
            shapes.Add($"TryInto_{literal}", Inlines(text.Length * 2));
            shapes.Add($"CopyInto_{literal}", Inlines(text.Length * 2));
        }
        foreach (var length in MemoryCopies)
        {
            Add($"Memory_{length}",
                $"var s = Make<byte>(300, 3); var d = Make<byte>(300, 5); fixed (byte* sp = s, dp = d) " +
                $"Buffer.MemoryCopy(sp, dp, 300, {length}); return Hash(d);",
                Copy<byte>(length, 300, 300), Inlines(length));
        }
        // Into a stackalloc buffer from an array the caller may pass as null: the span's null-array arm throws for any
        // count but 0, so only the copy's count reaches it, though the stackalloc comes first in its block.
        foreach (var count in StackCopies)
        {
            methods.AppendLine(
                $"[MethodImpl(MethodImplOptions.NoInlining)] public static int Stack_{count}_Of(byte[] source) {{ " +
                $"Span<byte> buffer = stackalloc byte[{count + 2}]; source.AsSpan(0, {count}).CopyTo(buffer); var hash = 17; " +
                "foreach (var value in buffer) hash = unchecked(hash * 31 + value); return hash; }");
            Add($"Stack_{count}",
                $"var hash = Stack_{count}_Of(Make<byte>({count + 3}, 3)); " +
                $"try {{ return hash * 3 + Stack_{count}_Of(null); }} catch (ArgumentOutOfRangeException) {{ return hash * 3 - 1; }}",
                Stack(count), null);
            shapes.Add($"Stack_{count}_Of", Inlines(count));
        }
        foreach (var length in NullReads)
        {
            Add($"Null_{length}",
                $"var d = new byte[64]; try {{ MemoryMarshal.CreateReadOnlySpan(ref Unsafe.NullRef<byte>(), {length}).CopyTo(d); " +
                "return 1; } catch (NullReferenceException) { return 2; }",
                length < 4 ? 2 : 1, Inlines(length));
        }
        var source = $$"""
            using System;
            using System.Runtime.CompilerServices;
            using System.Runtime.InteropServices;

            public struct Pair
            {
                public long First;
                public long Second;
            }

            public static unsafe class EntryPoint
            {
                {{methods}}

                // A length a parameter decides keeps its call.
                [MethodImpl(MethodImplOptions.NoInlining)]
                public static int Variable(int count)
                {
                    var source = Make<byte>(count + 3, 3);
                    var destination = Make<byte>(count + 8, 5);
                    source.AsSpan(0, count).CopyTo(destination);
                    return Hash(destination);
                }

                {{Helpers}}

                private static int Checks()
                {
                    {{checks}}
                    return 0;
                }

                public static int Run(int input)
                {
                    if (Checks() is var failed and < 0) return failed;
                    if (Variable(16) != {{Copy<byte>(16)}} || Variable(3) != {{Copy<byte>(3)}}) return -100000;
                    return {{numbered}};
                }
            }
            """;
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedUnsafeSource("KnownLengthMemmove", source);

        var compilation = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Target: target, Optimization: optimization));

        var inlines = optimization is FinalWasmOptimization.O1 or FinalWasmOptimization.O3;
        var unexpected = new List<string>();
        foreach (var (name, known) in shapes)
        {
            var body = Assert.Single(compilation.Program.Methods.Values, method => method.Method.Definition.LoopTwinOf is null && method.Method.Definition.Name == name).Body;
            if (inlines ? known is { } copiesInline && !(copiesInline ? CopiesInline(body) : CallsSpanMemmove(body))
                : body.Instructions.Any(static instruction => instruction.Operation == CilOperation.CopyBlock))
            {
                unexpected.Add(name + ": " + string.Join(' ', body.Instructions.Select(static instruction =>
                    instruction.Operand is CilOperand.MethodInstance { Value.Definition.Name: var called }
                        ? called
                        : instruction.Operation.ToString())));
            }
        }
        Assert.True(unexpected.Count == 0, string.Join('\n', unexpected));
        if (inlines)
        {
            Assert.True(CallsSpanMemmove(
                Assert.Single(compilation.Program.Methods.Values, static method => method.Method.Definition.LoopTwinOf is null && method.Method.Definition.Name == "Variable").Body));
        }
        Assert.Equal(numbered, ExecuteWithStandardWasiNode(compilation.ApplicationModule, assets.Directory, 0, target,
            compilation.StaticDataEnd));
    }

    // The source's helpers, which the desktop methods below copy.
    private const string Helpers = """
        private static T[] Make<T>(int length, int seed) where T : unmanaged
        {
            var array = new T[length];
            var bytes = MemoryMarshal.AsBytes(array.AsSpan());
            for (var index = 0; index < bytes.Length; index++) bytes[index] = (byte)(index * 7 + seed);
            return array;
        }

        private static int Hash<T>(T[] array) where T : unmanaged
        {
            var hash = 17;
            foreach (var value in MemoryMarshal.AsBytes(array.AsSpan())) hash = unchecked(hash * 31 + value);
            return hash;
        }
        """;

    private static bool Inlines(int bytes) => bytes is 0 or >= 4 and <= 128;

    private static int Copy<T>(int count, int sourceLength = -1, int destinationLength = -1) where T : unmanaged
    {
        var source = Make<T>(sourceLength < 0 ? count + 3 : sourceLength, 3);
        var destination = Make<T>(destinationLength < 0 ? count + 8 : destinationLength, 5);
        source.AsSpan(0, count).CopyTo(destination);
        return Hash(destination);
    }

    private static int Forward(int length, int shift)
    {
        var a = Make<byte>(300, 3);
        a.AsSpan(0, length).CopyTo(a.AsSpan(shift));
        return Hash(a);
    }

    private static int Backward(int length, int shift)
    {
        var a = Make<byte>(300, 3);
        a.AsSpan(shift, length).CopyTo(a);
        return Hash(a);
    }

    private static int TryCopy(string literal, int length)
    {
        var d = Make<char>(length, 5);
        var copied = literal.TryCopyTo(d);
        return Hash(d) * 2 + (copied ? 1 : 0);
    }

    private static int Into(string literal)
    {
        var d = Make<char>(80, 5);
        var s = Make<char>(2, 5);
        var copied = literal.TryCopyTo(d);
        var fits = literal.TryCopyTo(s);
        literal.CopyTo(d.AsSpan(1));
        return Hash(d) * 4 + Hash(s) * 2 + (copied ? 1 : 0) + (fits ? 2 : 0);
    }

    private static int SpanCopy(string literal)
    {
        var d = Make<char>(80, 5);
        literal.AsSpan().CopyTo(d);
        return Hash(d);
    }

    private static int Stack(int count)
    {
        var hash = StackOf(Make<byte>(count + 3, 3), count);
        try
        {
            return unchecked(hash * 3 + StackOf(null, count));
        }
        catch (ArgumentOutOfRangeException)
        {
            return unchecked(hash * 3 - 1);
        }
    }

    private static int StackOf(byte[]? source, int count)
    {
        Span<byte> buffer = stackalloc byte[count + 2];
        source.AsSpan(0, count).CopyTo(buffer);
        var hash = 17;
        foreach (var value in buffer)
        {
            hash = unchecked(hash * 31 + value);
        }
        return hash;
    }

    private static T[] Make<T>(int length, int seed) where T : unmanaged
    {
        var array = new T[length];
        var bytes = MemoryMarshal.AsBytes(array.AsSpan());
        for (var index = 0; index < bytes.Length; index++)
        {
            bytes[index] = (byte)(index * 7 + seed);
        }
        return array;
    }

    private static int Hash<T>(T[] array) where T : unmanaged
    {
        var hash = 17;
        foreach (var value in MemoryMarshal.AsBytes(array.AsSpan()))
        {
            hash = unchecked(hash * 31 + value);
        }
        return hash;
    }

    private static bool CopiesInline(CilMethodBody body) =>
        body.Instructions.Any(static instruction => instruction.Operation is CilOperation.CopyBlock or CilOperation.Unaligned) &&
        !body.Instructions.Any(static instruction => instruction.Operation is CilOperation.Call or CilOperation.CallVirtual &&
            instruction.Operand is CilOperand.MethodInstance { Value.Definition.Name: "Memmove" or "MemoryCopy" or "CopyTo" or "TryCopyTo" });

    private static bool CallsSpanMemmove(CilMethodBody body) => body.Instructions.Any(static instruction =>
        instruction.Operation == CilOperation.Call &&
        instruction.Operand is CilOperand.MethodInstance { Value: { Definition.Name: "Memmove", DeclaringType.FullName: "System.SpanHelpers" } });

    private readonly record struct Pair(long First, long Second);
}
