// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// The optimizing presets version span loops: a test ahead of the loop picks a copy whose element accesses check nothing,
// where no element the loop reads is at address 0, and the loop as written elsewhere (NullManagedAddressCompilationTests
// holds every level to O0's throws). None keeps each access's check. A null check is an address's eqz, an if and the
// NullReferenceException throw (its kind an i64 on wasm64); a throw's own test of its exception, which then throws the
// exception, is not one.
public sealed class ByRefLoopVersioningCompilationTests
{
    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;

        public struct Pair
        {
            public int A;
            public int B;
        }

        public ref struct Wrapper
        {
            public ReadOnlySpan<int> Span;
            public ReadOnlySpan<int>.Enumerator GetEnumerator() => Span.GetEnumerator();
        }

        public static class Loops
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Hash(ReadOnlySpan<char> text)
            {
                var hash = 17;
                for (var index = 0; index < text.Length; index++) hash = hash * 31 + text[index];
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Prefix(Span<int> values)
            {
                var sum = 1;
                for (var index = 0; index < values.Length; index++)
                {
                    sum += values[index];
                    values[index] = sum - values[index];
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Find(ReadOnlySpan<int> values, int target)
            {
                for (var index = 0; index < values.Length; index++) if (values[index] == target) return index;
                return -1;
            }

            // Upstream's generic IndexOfAny over a value type: each element searched for among the values.
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Nested(ref int first, int count, ref int values, int valueCount)
            {
                for (var index = 0; index < count; index++)
                {
                    var candidate = Unsafe.Add(ref first, index);
                    for (var value = 0; value < valueCount; value++)
                    {
                        if (Unsafe.Add(ref values, value) == candidate) return index;
                    }
                }
                return -1;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Fields(ReadOnlySpan<Pair> pairs)
            {
                var total = 1;
                foreach (ref readonly var pair in pairs) total += pair.A * pair.B;
                return total;
            }

            // An int index Unsafe.Add sign-extends, two elements ahead of the counter (one ahead could never pass int).
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int AheadSigned(ref int first, int count)
            {
                var total = 1;
                for (var index = 0; index < count; index++) total ^= Unsafe.Add(ref first, index + 2);
                return total;
            }

            // One element ahead, which an int bound cannot carry past int.MaxValue.
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int AheadOne(ref int first, int count)
            {
                var total = 1;
                for (var index = 0; index < count; index++) total ^= Unsafe.Add(ref first, index + 1);
                return total;
            }

            // Reads at an offset from the counter by values the loop leaves alone, which bounds versioning proves in
            // range at O3: a three-tap stencil, the row above at start + index - width, and a lookup at an index read
            // from memory, which only its own check bounds.
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Stencil(ReadOnlySpan<int> source, int start, int count)
            {
                var total = 0;
                for (var index = 0; index < count; index++)
                {
                    var at = start + index;
                    total += source[at - 1] + source[at] + source[at + 1];
                }
                return total;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void AddAbove(Span<int> pixels, int start, int count, int width)
            {
                for (var index = 0; index < count; index++)
                {
                    var at = start + index;
                    pixels[at] += pixels[at - width] | 1;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Lookup(ReadOnlySpan<int> keys, ReadOnlySpan<int> table, int count)
            {
                var total = 0;
                for (var index = 0; index < count; index++) total ^= table[keys[index] & 15] + index;
                return total;
            }

            // A foreach over a wrapper whose enumerator is the span's own, with the span a struct field of the enumerator.
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Wrapped(Wrapper wrapper)
            {
                var total = 1;
                foreach (var value in wrapper) total = total * 5 + value;
                return total;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Cursor(ReadOnlySpan<int> values)
            {
                ref var start = ref MemoryMarshal.GetReference(values);
                var total = 1;
                for (nint index = 0; index < values.Length; index++) total ^= Unsafe.Add(ref start, index) * 3;
                return total;
            }
        }

        public static class Searches
        {
            // Upstream's generic two-value search, specialized for int: what is left as the condition, two jumps into it,
            // and the counter read after the loop by its tail.
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Remaining<T>(ref T first, T value0, T value1, int length) where T : IEquatable<T>
            {
                T lookUp;
                var index = 0;
                if (default(T) != null || ((object?)value0 != null && (object?)value1 != null))
                {
                    while ((length - index) >= 4)
                    {
                        lookUp = Unsafe.Add(ref first, index);
                        if (value0.Equals(lookUp) || value1.Equals(lookUp)) return index;
                        lookUp = Unsafe.Add(ref first, index + 1);
                        if (value0.Equals(lookUp) || value1.Equals(lookUp)) return index + 1;
                        lookUp = Unsafe.Add(ref first, index + 2);
                        if (value0.Equals(lookUp) || value1.Equals(lookUp)) return index + 2;
                        lookUp = Unsafe.Add(ref first, index + 3);
                        if (value0.Equals(lookUp) || value1.Equals(lookUp)) return index + 3;
                        index += 4;
                    }
                    while (index < length)
                    {
                        lookUp = Unsafe.Add(ref first, index);
                        if (value0.Equals(lookUp) || value1.Equals(lookUp)) return index;
                        index++;
                    }
                }
                return -1;
            }

            // Leaves by goto to code that reads the counter, as upstream's IndexOf<T> does.
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Found(ref int first, int value, int length)
            {
                var index = 0;
                while ((length - index) > 1)
                {
                    if (value == Unsafe.Add(ref first, index)) goto Found;
                    if (value == Unsafe.Add(ref first, index + 1)) goto FoundNext;
                    index += 2;
                }
                while (index < length)
                {
                    if (value == Unsafe.Add(ref first, index)) goto Found;
                    index++;
                }
                return -1;
            FoundNext:
                index++;
            Found:
                return index;
            }

            // Upstream's LastIndexOfAny, unrolled by four: the length argument counted down as the body's first statement.
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Last(ref int first, int value0, int value1, int length)
            {
                int lookUp;
                while (length >= 4)
                {
                    length -= 4;
                    lookUp = Unsafe.Add(ref first, length + 3);
                    if (lookUp == value0 || lookUp == value1) return length + 3;
                    lookUp = Unsafe.Add(ref first, length + 2);
                    if (lookUp == value0 || lookUp == value1) return length + 2;
                    lookUp = Unsafe.Add(ref first, length + 1);
                    if (lookUp == value0 || lookUp == value1) return length + 1;
                    lookUp = Unsafe.Add(ref first, length);
                    if (lookUp == value0 || lookUp == value1) return length;
                }
                while (length > 0)
                {
                    length--;
                    lookUp = Unsafe.Add(ref first, length);
                    if (lookUp == value0 || lookUp == value1) return length;
                }
                return -1;
            }
        }

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                var values = new int[64];
                var pairs = new Pair[64];
                var text = new char[64];
                for (var index = 0; index < 64; index++)
                {
                    values[index] = index * 7 % 101 + 1;
                    pairs[index] = new Pair { A = index, B = index % 13 + 1 };
                    text[index] = (char)('a' + index % 26);
                }
                values[40] = input;
                var hash = Loops.Hash(text);
                var expected = 17;
                foreach (var character in text) expected = expected * 31 + character;
                if (hash != expected) return 1;
                if (Loops.Find(values, input) != 40) return 2;
                if (Loops.Nested(ref values[0], input, ref values[38], 3) != 38 ||
                    Loops.Nested(ref values[0], input - 10, ref values[38], 3) != -1) return 14;
                var fields = 1;
                foreach (var pair in pairs) fields += pair.A * pair.B;
                if (Loops.Fields(pairs) != fields) return 3;
                var cursor = 1;
                foreach (var value in values) cursor ^= value * 3;
                if (Loops.Cursor(values) != cursor) return 4;
                var wrapped = 1;
                foreach (var value in values) wrapped = wrapped * 5 + value;
                if (Loops.Wrapped(new Wrapper { Span = values }) != wrapped) return 15;
                var ahead = 1;
                for (var index = 2; index < 64; index++) ahead ^= values[index];
                // Counts from the input, so the calls are not specialized on a constant bound.
                if (Loops.AheadSigned(ref values[0], input + 20) != ahead) return 6;
                var one = 1;
                for (var index = 1; index < 64; index++) one ^= values[index];
                if (Loops.AheadOne(ref values[0], input + 21) != one) return 7;
                var copy = (int[])values.Clone();
                var sum = 1;
                for (var index = 0; index < 64; index++)
                {
                    sum += copy[index];
                    copy[index] = sum - copy[index];
                }
                if (Loops.Prefix(values) != sum || !values.AsSpan().SequenceEqual(copy)) return 5;
                // The offset loops, with starts and counts from the input so no call is specialized on a constant.
                var stencil = 0;
                for (var at = 1; at < input - 1; at++) stencil += values[at - 1] + values[at] + values[at + 1];
                if (Loops.Stencil(values, 1, input - 2) != stencil) return 8;
                var image = (int[])values.Clone();
                for (var at = input - 30; at < input - 10; at++) image[at] += image[at - 8] | 1;
                Loops.AddAbove(values, input - 30, 20, 8);
                if (!values.AsSpan().SequenceEqual(image)) return 9;
                var table = new int[16];
                for (var index = 0; index < 16; index++) table[index] = text[index] * 3;
                var lookup = 0;
                for (var index = 0; index < input; index++) lookup ^= table[values[index] & 15] + index;
                if (Loops.Lookup(values, table, input) != lookup) return 10;
                // Every length around the unrolled steps, every position found or not, counted from the input (the values
                // are distinct, and none is -1).
                var ramp = new int[20];
                for (var index = 0; index < ramp.Length; index++) ramp[index] = index * 5 + 1;
                for (var length = 0; length <= input - 22; length++)
                {
                    for (var at = 0; at < 20; at++)
                    {
                        var position = at < length ? at : -1;
                        if (Searches.Remaining(ref values[0], values[at], -1, length) != position) return 11;
                        if (Searches.Found(ref ramp[0], ramp[at], length) != position) return 12;
                        if (Searches.Last(ref ramp[0], -1, ramp[at], length) != position) return 13;
                    }
                }
                return input;
            }
        }
        """;

    // Versioned at O3 only, where bounds versioning runs, by its test of each span's run.
    private static readonly string[] BoundsVersioned = ["$Loops::Stencil", "$Loops::AddAbove", "$Loops::Lookup"];

    // Both loops of each search are versioned: the remaining-count or counted-down loop as well as its tail. The printer names a generic
    // method's instance by its token, so Remaining<int> is the Searches method over int.
    private static readonly (string Name, Func<string, bool> Matches)[] Searches =
    [
        ("Remaining<int>", static name => name.Contains("Searches::0x06", StringComparison.Ordinal) &&
            name.EndsWith("<primitive:i4>\"", StringComparison.Ordinal)),
        ("Found", static name => name == "$Searches::Found"),
        ("Last", static name => name == "$Searches::Last"),
    ];

    private static readonly string[] Versioned =
        ["$Loops::Hash", "$Loops::Prefix", "$Loops::Find", "$Loops::Fields", "$Loops::Cursor", "$Loops::AheadSigned", "$Loops::AheadOne"];

    // Versioned where the wrapper's GetEnumerator is inlined: O1 inlines only callees marked AggressiveInlining, so there
    // its loop moves an enumerator the call returned.
    private static readonly string[] InlinedVersioned = ["$Loops::Wrapped"];

    [Theory]
    [InlineData(FinalWasmOptimization.O1, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm64)]
    [InlineData(FinalWasmOptimization.Oz, WasmTarget.Wasm32)]
    public void TheOptimizingPresetsCopyEachLoopWithoutItsChecks(FinalWasmOptimization optimization, WasmTarget target)
    {
        var functions = Compile(optimization, target, out var result, out var assets);
        using (assets)
        {
            foreach (var name in optimization == FinalWasmOptimization.O1 ? Versioned : [.. Versioned, .. InlinedVersioned])
            {
                // The original runs beside the copy, or, at the speed presets, in the method's loop twin, which a failed
                // test calls.
                var loops = Loops(functions[name]);
                var checks = PrintedNullChecks.Of(functions[name]);
                Assert.True(loops.Count >= 2 || CallsItsTwin(functions[name], name), $"{name} has {loops.Count} loops");
                Assert.True(loops.Any(loop => !checks.IsIn(loop)), $"every loop of {name} checks an address");
            }
            Assert.Equal(42, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 42, target, result.StaticDataEnd));
        }
    }

    // At the speed presets, a loop holding a loop versions both at once: one test ahead of the nest, both loops' reads
    // unchecked, the twin where it fails. The size presets keep one function, so the inner loop is versioned alone and
    // the outer loop's read keeps its check.
    [Theory]
    [InlineData(FinalWasmOptimization.O1, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm64)]
    [InlineData(FinalWasmOptimization.Oz, WasmTarget.Wasm32)]
    public void AtTheSpeedPresetsALoopNestIsVersionedAhead(FinalWasmOptimization optimization, WasmTarget target)
    {
        var functions = Compile(optimization, target, out var result, out var assets);
        using (assets)
        {
            const string name = "$Loops::Nested";
            var loops = Loops(functions[name]);
            var checks = PrintedNullChecks.Of(functions[name]);
            if (optimization == FinalWasmOptimization.Oz)
            {
                Assert.Contains(loops, checks.IsIn);
            }
            else
            {
                Assert.True(CallsItsTwin(functions[name], name), $"{name} does not call its twin");
                Assert.False(checks.IsIn(Assert.Single(loops)), $"{name}'s loop checks an address");
            }
            Assert.Equal(42, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 42, target, result.StaticDataEnd));
        }
    }

    // A call of the loop twin of the method a function's name names: the twin's function has the method's name, which
    // the printer tells apart by its index.
    private static bool CallsItsTwin(string function, string name) =>
        function.Contains($"call $\"#func", StringComparison.Ordinal) &&
        Regex.IsMatch(function, $@"call \$""#func\d+ {Regex.Escape(name[1..])}""");

    // A loop whose condition counts what is left, entered by two jumps or reading its counter after it, has a copy without
    // checks too: each search ends with two loops that check no address, its main loop's and its tail's.
    [Theory]
    [InlineData(FinalWasmOptimization.O1, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm64)]
    [InlineData(FinalWasmOptimization.Oz, WasmTarget.Wasm32)]
    public void RemainingCountLoopsAreCopiedWithoutTheirChecks(FinalWasmOptimization optimization, WasmTarget target)
    {
        var functions = Compile(optimization, target, out var result, out var assets);
        using (assets)
        {
            foreach (var (name, matches) in Searches)
            {
                var function = Assert.Single(functions, function => matches(function.Key)).Value;
                var checks = PrintedNullChecks.Of(function);
                var copies = Loops(function).Count(loop => !checks.IsIn(loop));
                Assert.True(copies >= 2, $"{name} has {copies} loops without checks");
            }
            Assert.Equal(42, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 42, target, result.StaticDataEnd));
        }
    }

    // At O3 bounds versioning's copy proves each offset read in range, and its test of the span's whole run proves none
    // of them at address 0, so one loop of each function checks no address.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void OffsetReadsInABoundsVersionedCopyCheckNoAddress(WasmTarget target)
    {
        var functions = Compile(FinalWasmOptimization.O3, target, out var result, out var assets);
        using (assets)
        {
            foreach (var name in BoundsVersioned)
            {
                var loops = Loops(functions[name]);
                var checks = PrintedNullChecks.Of(functions[name]);
                Assert.True(loops.Count >= 2 || CallsItsTwin(functions[name], name), $"{name} has {loops.Count} loops");
                Assert.True(loops.Any(loop => !checks.IsIn(loop)), $"every loop of {name} checks an address");
            }
            Assert.Equal(42, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 42, target, result.StaticDataEnd));
        }
    }

    // A read whose int index Unsafe.Add sign-extends, k elements ahead of the counter, versions only while the last index,
    // bound - 1 + k, stays within int: the test compares the bound with int.MaxValue - k + 1 (a cgt after the constant),
    // which an int bound always passes for k = 1, so a read one element ahead has none.
    [Fact]
    public void ASignExtendedIndexAheadOfTheCounterIsBoundedByIntMaxValue()
    {
        var functions = Compile(FinalWasmOptimization.O3, WasmTarget.Wasm32, out var result, out var assets);
        using (assets)
        {
            Assert.True(BoundTests(result, "AheadSigned", int.MaxValue - 1) == 1, Listing(result, "AheadSigned"));
            Assert.True(BoundTests(result, "AheadOne", int.MaxValue) == 0, Listing(result, "AheadOne"));
            Assert.True(Loops(functions["$Loops::AheadOne"]).Count >= 2 || CallsItsTwin(functions["$Loops::AheadOne"], "$Loops::AheadOne"),
                "AheadOne is not versioned");
            Assert.Equal(42, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 42, WasmTarget.Wasm32,
                result.StaticDataEnd));
        }

        static ImmutableArray<CilInstruction> Instructions(CompilationResult result, string name) =>
            result.Program.Methods.Values.Single(method => method.Method.Definition.Name == name &&
                method.Method.Definition.LoopTwinOf is null).Body.Instructions;

        static string Listing(CompilationResult result, string name) =>
            string.Join('\n', Instructions(result, name).Select(static instruction => $"{instruction.Operation} {instruction.Operand}"));

        static int BoundTests(CompilationResult result, string name, int constant)
        {
            var instructions = Instructions(result, name);
            return Enumerable.Range(0, instructions.Length - 1).Count(index =>
                instructions[index] is { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: var value } } &&
                value == constant && instructions[index + 1].Operation == CilOperation.CompareGreaterThanSigned);
        }
    }

    [Fact]
    public void NoneKeepsEachAccessCheck()
    {
        var functions = Compile(FinalWasmOptimization.None, WasmTarget.Wasm32, out var result, out var assets);
        using (assets)
        {
            foreach (var name in Versioned)
            {
                var loops = Loops(functions[name]);
                var checks = PrintedNullChecks.Of(functions[name]);
                Assert.NotEmpty(loops);
                Assert.All(loops, loop => Assert.True(checks.IsIn(loop), $"a loop of {name} checks no address"));
            }
            Assert.Equal(42, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 42, WasmTarget.Wasm32,
                result.StaticDataEnd));
        }
    }

    private static Dictionary<string, string> Compile(
        FinalWasmOptimization optimization, WasmTarget target, out CompilationResult result, out TestAssets assets)
    {
        assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource($"ByRefLoopVersioning_{optimization}_{target}", Source);
        result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: target, Optimization: optimization));
        var module = Path.Combine(assets.Directory, "application.wasm");
        File.WriteAllBytes(module, result.ApplicationModule);
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        var printed = services.GetRequiredService<IWasmTools>().Run("print", module);
        Assert.True(printed.ExitCode == 0, printed.StandardError);
        return Regex.Split(printed.StandardOutput, @"\n\s*\(func ")
            .Skip(1)
            .ToDictionary(static function => function[..function.IndexOfAny([' ', '\n'])], StringComparer.Ordinal);
    }

    // The text of each outermost loop of a printed function: the printer indents a construct's body past its opening
    // line, so a loop runs until a line indented no further than its own.
    private static List<string> Loops(string function)
    {
        var lines = function.Split('\n');
        var loops = new List<string>();
        for (var index = 0; index < lines.Length; index++)
        {
            if (!lines[index].TrimStart().StartsWith("loop", StringComparison.Ordinal)) continue;
            var indent = Indent(lines[index]);
            var end = index + 1;
            while (end < lines.Length && (lines[end].Trim().Length == 0 || Indent(lines[end]) > indent)) end++;
            loops.Add(string.Join('\n', lines[index..end]));
            index = end - 1;
        }
        return loops;

        static int Indent(string line) => line.Length - line.TrimStart().Length;
    }
}
