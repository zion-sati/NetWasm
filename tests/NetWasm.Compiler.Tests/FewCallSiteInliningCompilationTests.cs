// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.RegularExpressions;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// At O3, a loop-free callee that only two calls in the whole program make, each outside its caller's loops, is inlined
// at both (FewCallSiteInliningProgramReducer), whatever its size: Binaryen would inline it with one caller, and leaves it
// a call with two. A callee with three calls, with a call inside a loop, with a call of its own or with a loop stays a
// call, and so does every one of them at Oz. Each result is desktop .NET's.
public sealed partial class FewCallSiteInliningCompilationTests
{
    private const string Source = """
        using System.Runtime.CompilerServices;

        public static class EntryPoint
        {
            // Straight-line arithmetic, more than the speed policy inlines on its own outside a loop; no loops, no calls.
            private static int Mix(int[] values, int seed)
            {
                var a = seed ^ values[0];
                var b = seed * 31 + values[1];
                a = a * 1103515245 + values[2];
                b ^= a >> 7;
                a += (b & 1) != 0 ? b : -(b >> 3);
                b = b * 69069 + values[3];
                a ^= b >> 5;
                b += (a & 2) != 0 ? a : -(a >> 2);
                a = a * 22695477 + values[4];
                b ^= a >> 11;
                a += (b & 4) != 0 ? b : -(b >> 4);
                values[5] = a ^ b;
                return a + b * 3;
            }

            // The same, called three times.
            private static int MixThree(int[] values, int seed)
            {
                var a = seed ^ values[1];
                var b = seed * 37 + values[2];
                a = a * 69069 + values[3];
                b ^= a >> 5;
                a += (b & 2) != 0 ? b : -(b >> 2);
                b = b * 1664525 + values[4];
                a ^= b >> 9;
                b += (a & 1) != 0 ? a : -(a >> 3);
                a = a * 1103515245 + values[5];
                b ^= a >> 13;
                a += (b & 8) != 0 ? b : -(b >> 5);
                values[6] = a ^ b;
                return a + b * 5;
            }

            // The same, called once outside a loop and once inside one.
            private static int MixInLoop(int[] values, int seed)
            {
                var a = seed ^ values[2];
                var b = seed * 41 + values[3];
                a = a * 1664525 + values[4];
                b ^= a >> 9;
                a += (b & 4) != 0 ? b : -(b >> 4);
                b = b * 22695477 + values[5];
                a ^= b >> 7;
                b += (a & 8) != 0 ? a : -(a >> 1);
                a = a * 69069 + values[6];
                b ^= a >> 3;
                a += (b & 16) != 0 ? b : -(b >> 6);
                values[7] = a ^ b;
                return a + b * 7;
            }

            // The same, making a call of its own.
            private static int MixCalling(int[] values, int seed)
            {
                var a = seed ^ values[3];
                var b = seed * 43 + values[4];
                a = a * 22695477 + values[5];
                b ^= a >> 11;
                a += (b & 8) != 0 ? b : -(b >> 5);
                b = b * 1103515245 + values[6];
                a ^= b >> 3;
                b += (a & 4) != 0 ? a : -(a >> 2);
                a = a * 1664525 + values[7];
                b ^= a >> 9;
                a += (b & 2) != 0 ? b : -(b >> 1);
                values[8] = a ^ b;
                return Escape(a) + b * 9;
            }

            // A loop, called twice outside loops like Mix.
            private static int MixLooping(int[] values, int seed)
            {
                var a = seed;
                var b = seed * 47 + 19;
                for (var i = 0; i < values.Length; i++)
                {
                    a = a * 1103515245 + values[i];
                    b ^= a >> 7;
                    if ((b & 1) != 0) a += b; else a -= b >> 3;
                    values[i] = a ^ b;
                }
                return a + b * 11;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Escape(int value) => value ^ 0x5bd1e995;

            public static int Run(int input)
            {
                var values = new int[16 + input];
                for (var i = 0; i < values.Length; i++) values[i] = i * 7 + input;
                var sum = Mix(values, input) + Mix(values, input + 1);
                sum += MixThree(values, 1) + MixThree(values, 2) + MixThree(values, 3);
                sum += MixInLoop(values, 9);
                for (var k = 0; k < 2; k++) sum += MixInLoop(values, k);
                sum += MixCalling(values, 5) + MixCalling(values, 6);
                sum += MixLooping(values, 7) + MixLooping(values, 8);
                return sum;
            }
        }
        """;

    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.Oz)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.None)]
    public void SpeedBuildsInlineACalleeWithTwoCallsOutsideLoops(WasmTarget target, FinalWasmOptimization preset)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("FewCallSiteInlining", Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Target: target, Optimization: preset));

        if (preset != FinalWasmOptimization.None)
        {
            var calls = Calls().Matches(Print(assets, result)).Select(static match => match.Groups[1].Value).ToHashSet();
            Assert.Equal(preset != FinalWasmOptimization.O3, calls.Contains("Mix"));
            Assert.Contains("MixThree", calls);
            Assert.Contains("MixInLoop", calls);
            Assert.Contains("MixCalling", calls);
            Assert.Contains("MixLooping", calls);
        }

        foreach (var (input, expected) in new[] { (0, 1498810074), (1, -280605120), (5, -898903552) })
        {
            Assert.Equal(expected,
                ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, input, target, result.StaticDataEnd));
        }
    }

    private const string ShuffleSource = """
        using System.Runtime.CompilerServices;
        using System.Runtime.Intrinsics;

        public static class EntryPoint
        {
            // Straight-line: a constant lane permutation and arithmetic around it, more than the speed policy inlines on its
            // own outside a loop.
            private static int Permute(int[] values, int at)
            {
                var vector = Vector128.Create(values[at], values[at + 1], values[at + 2], values[at + 3]);
                var swapped = Vector128.Shuffle(vector, Vector128.Create(2, 3, 0, 1));
                var mixed = swapped * Vector128.Create(3, 5, 7, 11) + vector;
                var a = mixed.GetElement(0) ^ mixed.GetElement(3);
                var b = mixed.GetElement(1) * 31 + mixed.GetElement(2);
                a += (b & 1) != 0 ? b : -(b >> 3);
                values[at] = a;
                values[at + 1] = b;
                return a * 7 + b;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Whole(int[] values) => Permute(values, 0) * 7 + values[^1];

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Tail(int[] values) => Permute(values, 4) * 5 + values[^1];

            public static int Run(int input)
            {
                var values = new int[37 + input];
                for (var i = 0; i < values.Length; i++) values[i] = i * 3 + input;
                return Whole(values) * 31 + Tail(values);
            }
        }
        """;

    // A helper inlined at its two calls is optimized again in each caller, and its constant lane permutation stays one
    // i8x16.shuffle there (ConstantShuffleRewriter): a caller still holding its first optimization's proofs would skip
    // that rule and keep the general shuffle, a swizzle by a computed mask.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnInlinedCalleesConstantShuffleStaysAShuffle(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("FewCallSiteShuffle", ShuffleSource);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Target: target, Optimization: FinalWasmOptimization.O3));

        var printed = Print(assets, result);
        foreach (var caller in new[] { "Whole", "Tail" })
        {
            var function = printed.Split("(func ").Single(text => text.StartsWith($"$EntryPoint::{caller} ", StringComparison.Ordinal));
            Assert.Contains("i8x16.shuffle", function, StringComparison.Ordinal);
            Assert.DoesNotContain("i8x16.swizzle", function, StringComparison.Ordinal);
        }
        foreach (var (input, expected) in new[] { (0, 141279), (1, 104969), (5, 176743) })
        {
            Assert.Equal(expected,
                ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, input, target, result.StaticDataEnd));
        }
    }

    // Mix never sees Kind.None, so the code only that value runs is cut: Name's text, and the call of it here, without which
    // Mix makes no call and could be inlined into its two callers. Run joins only strings that are not null, so
    // string.Concat loses its code for null, which Name's text would run. Large holds more locals than the check of the cut
    // follows through every block: were Mix inlined there after the cut, as it was written, Name's text would look reached.
    private static readonly string ManyLocalsSource = $$"""
        using System.Runtime.CompilerServices;

        public enum Kind { None, Text, Number }

        public static class EntryPoint
        {
            private static readonly string[] s_log = new string[2];

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Kind Of(int n) => (n & 1) != 0 ? Kind.Text : Kind.Number;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Text(int n) => (n & 1) != 0 ? "odd" : "even";

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Name(Kind kind, int x)
            {
                if (kind == Kind.Number)
                {
                    s_log[x & 1] = "number " + x;
                    return s_log.Length;
                }
                return x + 5;
            }

            private static int Mix(Kind a, Kind b, int[] v, int x)
            {
                Kind k;
                if (x > 3) k = a; else k = b;
                {{Lines(24, static i => $"if ((v[{i % 8}] & {1 << (i % 5)}) != 0) v[{(i + 1) % 8}] += {i + 3}; else v[{(i + 3) % 8}] ^= {i * 5 + 1};")}}
                return k == Kind.None ? Name(Kind.Number, x) : v[1] + (int)k;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Small(int[] v, int x) => Mix(Of(x), Of(x + 1), v, x) + Name(Kind.Text, x);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Large(int[] v, int x)
            {
                {{Lines(100, static i => $"var s{i} = Of(x + {i});")}}
                var r = Mix(Of(x), Of(x + 2), v, x);
                {{Lines(100, static i => $"r = r * 3 + (int)s{i};")}}
                return r;
            }

            public static int Run(int input)
            {
                var v = new int[8];
                for (var i = 0; i < v.Length; i++) v[i] = i * 11 + input;
                if (input > 100) s_log[0] = string.Concat(Text(input), Text(input + 1));
                return Small(v, input) * 31 + Large(v, input + 3);
            }
        }
        """;

    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O1)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.Oz)]
    public void ACallerOfManyLocalsTakesACalleeWhoseCodeWasCut(WasmTarget target, FinalWasmOptimization preset)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("FewCallSiteManyLocals", ManyLocalsSource);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Target: target, Optimization: preset));

        foreach (var (input, expected) in new[] { (0, 1478755170), (1, 337510632), (5, 134584881) })
        {
            Assert.Equal(expected,
                ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, input, target, result.StaticDataEnd));
        }
    }

    private static string Lines(int count, Func<int, string> line) => string.Join(" ", Enumerable.Range(0, count).Select(line));

    private static string Print(TestAssets assets, CompilationResult result)
    {
        var module = Path.Combine(assets.Directory, "application.wasm");
        File.WriteAllBytes(module, result.ApplicationModule);
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        var printed = services.GetRequiredService<IWasmTools>().Run("print", module);
        Assert.True(printed.ExitCode == 0, printed.StandardError);
        return printed.StandardOutput;
    }

    [GeneratedRegex(@"call \$EntryPoint::(Mix\w*)\b")]
    private static partial Regex Calls();
}
