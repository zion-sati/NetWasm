// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.RegularExpressions;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

public sealed partial class ScalarCallPreservationCompilationTests
{
    [Theory]
    [InlineData(WasmTarget.Wasm32, ManagedScalarCallPreservation.Enabled, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm64, ManagedScalarCallPreservation.Enabled, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm32, ManagedScalarCallPreservation.Disabled, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm64, ManagedScalarCallPreservation.Disabled, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm32, ManagedScalarCallPreservation.Auto, FinalWasmOptimization.Oz)]
    [InlineData(WasmTarget.Wasm64, ManagedScalarCallPreservation.Auto, FinalWasmOptimization.Oz)]
    public void PreservesScalarBitsAndExceptionalReturn(
        WasmTarget target, ManagedScalarCallPreservation preservation, FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("ScalarCallPreservationFixture", Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: target,
            Optimization: optimization,
            OptimizationOverrides: new(ScalarCallPreservation: preservation)));

        Assert.Equal(0, ExecuteWithStandardWasiNode(result.ApplicationModule,
            assets.Directory, 0, target, result.StaticDataEnd));
    }

    // A value that a loop changes is stored once after the loop and read back behind the call, so the engine keeps no copy of it on
    // the stack inside the loop. At Oz only floating-point values are: no register of theirs keeps its value across a call.
    [Theory]
    [InlineData(FinalWasmOptimization.Oz, false)]
    [InlineData(FinalWasmOptimization.O3, true)]
    public void AValueALoopChangesIsStoredBeforeTheCallBehindIt(FinalWasmOptimization optimization, bool integers)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("ScalarCallPreservationShapes", Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Optimization: optimization));
        var module = Path.Combine(assets.Directory, "application.wasm");
        File.WriteAllBytes(module, result.ApplicationModule);
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        var printed = services.GetRequiredService<IWasmTools>().Run("print", module);
        Assert.True(printed.ExitCode == 0, printed.StandardError);
        string Code(string method) => Assert.Single(Functions().Matches(printed.StandardOutput).Select(static function => function.Value),
            function => function.Split('\n')[0].Contains($"EntryPoint::{method} ", StringComparison.Ordinal));

        Assert.Contains("f32", StoredLocals("AllocatingSingle"));
        Assert.Contains("f64", StoredLocals("AllocatingDouble"));
        Assert.Equal(integers, StoredLocals("AllocatingInteger").Contains("i64"));

        string[] StoredLocals(string method) => [.. StoredLocal().Matches(Code(method)).Select(static store => store.Groups["type"].Value)];
    }

    [GeneratedRegex(@"local\.(get|tee) \d+\n\s*(?<type>[if](32|64))\.store")]
    private static partial Regex StoredLocal();

    [GeneratedRegex(@"\(func \$\S+.*?(?=\n  \(func |\n  \(type |\z)", RegexOptions.Singleline)]
    private static partial Regex Functions();

    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;

        public static class EntryPoint
        {
            private static int s_calls;
            private static object s_sink = new();

            private sealed class Holder(int tag)
            {
                public int Tag { get; } = tag;
            }

            // After the loop, the value is live across allocations and a type test before its use: each one calls.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static float AllocatingSingle(float initial, float replacement, int count, int tag)
            {
                var value = initial;
                for (var i = 0; i < count; i++) value = replacement;
                object boxed = tag;
                var array = new int[count + 1];
                var holder = new Holder(tag);
                if (boxed is string) return float.NaN;
                s_sink = (holder.Tag + array.Length, boxed);
                return value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static double AllocatingDouble(double initial, double replacement, int count, int tag)
            {
                var value = initial;
                for (var i = 0; i < count; i++) value = replacement;
                object boxed = tag;
                var array = new int[count + 1];
                var holder = new Holder(tag);
                if (boxed is string) return double.NaN;
                s_sink = (holder.Tag + array.Length, boxed);
                return value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long AllocatingInteger(long initial, long replacement, int count, int tag)
            {
                var value = initial;
                for (var i = 0; i < count; i++) value = replacement;
                object boxed = tag;
                var array = new int[count + 1];
                var holder = new Holder(tag);
                if (boxed is string) return 0;
                s_sink = (holder.Tag + array.Length, boxed);
                return value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Touch(bool fail)
            {
                s_calls++;
                if (fail) throw new InvalidOperationException();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static float Single(float initial, float replacement, int count, bool fail)
            {
                var value = initial;
                for (var i = 0; i < count; i++) value = replacement;
                Touch(fail);
                return value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static double Double(double initial, double replacement, int count, bool fail)
            {
                var value = initial;
                for (var i = 0; i < count; i++) value = replacement;
                Touch(fail);
                return value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Integer(long initial, long replacement, int count, bool fail)
            {
                var value = initial;
                for (var i = 0; i < count; i++) value = replacement;
                Touch(fail);
                return value;
            }

            public static int Run(int input)
            {
                int[] singles = [0, int.MinValue, 1, 0x7f800000, unchecked((int)0xff800000), 0x7fc12345, 0x3fc00000];
                long[] doubles = [0, long.MinValue, 1, 0x7ff0000000000000, unchecked((long)0xfff0000000000000), 0x7ff8123456789abc, 0x3ff8000000000000];
                for (var i = 0; i < singles.Length; i++)
                {
                    var single = BitConverter.Int32BitsToSingle(singles[i]);
                    var number = BitConverter.Int64BitsToDouble(doubles[i]);
                    if (BitConverter.SingleToInt32Bits(Single(single, 3, 0, false)) != singles[i]) return 1;
                    if (BitConverter.SingleToInt32Bits(Single(3, single, 3, false)) != singles[i]) return 2;
                    if (BitConverter.DoubleToInt64Bits(Double(number, 3, 0, false)) != doubles[i]) return 3;
                    if (BitConverter.DoubleToInt64Bits(Double(3, number, 3, false)) != doubles[i]) return 4;
                    if (BitConverter.SingleToInt32Bits(AllocatingSingle(single, 3, 0, i)) != singles[i]) return 10;
                    if (BitConverter.SingleToInt32Bits(AllocatingSingle(3, single, 3, i)) != singles[i]) return 11;
                    if (BitConverter.DoubleToInt64Bits(AllocatingDouble(number, 3, 0, i)) != doubles[i]) return 12;
                    if (BitConverter.DoubleToInt64Bits(AllocatingDouble(3, number, 3, i)) != doubles[i]) return 13;
                    if (((ValueTuple<int, object>)s_sink).Item1 != i + 4 || (int)((ValueTuple<int, object>)s_sink).Item2 != i) return 14;
                }
                long[] integers = [long.MinValue, long.MaxValue, 0, -1, 1];
                for (var i = 0; i < integers.Length; i++)
                {
                    if (Integer(integers[i], 3, 0, false) != integers[i]) return 7;
                    if (Integer(3, integers[i], 3, false) != integers[i]) return 8;
                    if (AllocatingInteger(integers[i], 3, 0, i) != integers[i]) return 15;
                    if (AllocatingInteger(3, integers[i], 3, i) != integers[i]) return 16;
                }
                var caught = 0;
                try { Single(1, 2, 3, true); }
                catch (InvalidOperationException) { caught++; }
                try { Double(1, 2, 3, true); }
                catch (InvalidOperationException) { caught++; }
                try { Integer(1, 2, 3, true); }
                catch (InvalidOperationException) { caught++; }
                if (caught != 3 || s_calls != singles.Length * 4 + integers.Length * 2 + 3) return 5;
                // A normal invocation after unwinding must still have a valid frame.
                if (Double(1, 2, 3, false) != 2 || Single(1, 2, 3, false) != 2) return 6;
                if (Integer(1, 2, 3, false) != 2) return 9;
                return 0;
            }
        }
        """;
}
