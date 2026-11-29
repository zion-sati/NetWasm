// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// A struct a method builds in a local and returns lives in its return lanes: each field store writes a lane, a narrow
// signed field's value sign-extended as the field reads it, and the caller reads each field as desktop reads it.
public sealed class ReturnLaneFieldCompilationTests
{
    private const string Source = """
        using System.Runtime.CompilerServices;

        public struct Small
        {
            public sbyte A;
            public short B;
            public byte C;
            public int D;
        }

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Small Make(int x)
            {
                Small value = default;
                // A read of a lane nothing has stored yet, beside the stored ones.
                value.D = value.C + x;
                value.A = (sbyte)(x * 51);
                value.B = (short)(x * -7000);
                value.C = (byte)(x * 60);
                value.D += value.A + value.B;
                return value;
            }

            public static int Run(int input)
            {
                var made = Make(input);
                return made.A + made.B * 10 + made.C * 100 + made.D * 1000;
            }
        }
        """;

    [Theory]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm64)]
    [InlineData(FinalWasmOptimization.Oz, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O1, WasmTarget.Wasm32)]
    public void FieldsOfAStructReturnedInLanesWrapAsTheirTypesDo(FinalWasmOptimization optimization, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource($"ReturnLaneFields_{optimization}_{target}", Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: target, Optimization: optimization));

        Assert.Equal(Desktop(3), ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 3, target, result.StaticDataEnd));
    }

    // A struct with a struct field is not split into locals, so its field reads stay reads of its address; returned in
    // lanes, each read of a field lane reads that lane. The struct is generic, whose field accesses name their instance
    // fields, as the lane planner reads them.
    private const string NestedSource = """
        using System.Runtime.CompilerServices;

        public struct Inner
        {
            public int A;
        }

        public struct Outer<T>
        {
            public Inner In;
            public T X;
            public int Y;
        }

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Outer<int> Make(int x)
            {
                Outer<int> value = default;
                value.X = value.Y + x;
                value.Y = x * 3;
                // Not `+=`, which takes the field's address.
                value.X = value.X + value.Y;
                return value;
            }

            // A static field read between the local's clear and its return may run a class constructor, which could
            // collect, so the local keeps its frame.
            private static int Factor = 2;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Outer<int> MakeCalling(int x)
            {
                Outer<int> value = default;
                value.Y = x * Factor;
                return value;
            }

            // Takes the whole value, so a caller's local holding it is materialized for the call.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Sum(Outer<int> value) => value.X * 100 + value.Y * 10 + value.In.A;

            // An argument passed by its fields, changed, then passed on whole.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Use(Outer<int> value)
            {
                value.Y = value.X + value.Y;
                return Sum(value);
            }

            public static int Run(int input)
            {
                var made = Make(input);
                var direct = made.X * 100 + made.Y * 10 + made.In.A;
                // A call's result kept in a local, changed, then passed on whole.
                made.Y = made.X + 1;
                return direct * 1000000 + Sum(made) * 1000 + Use(made) % 1000 + MakeCalling(input).Y;
            }
        }
        """;

    [Theory]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.Oz, WasmTarget.Wasm64)]
    [InlineData(FinalWasmOptimization.O1, WasmTarget.Wasm32)]
    public void FieldsOfAStructWithAStructFieldReadTheirLanes(FinalWasmOptimization optimization, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource($"ReturnLaneNested_{optimization}_{target}", NestedSource);
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: target, Optimization: optimization));

        Assert.Equal(DesktopNested(4), ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 4, target, result.StaticDataEnd));
    }

    // NestedSource's Run, as desktop runs it.
    private static int DesktopNested(int x)
    {
        int Sum(int a, int b) => a * 100 + b * 10;
        var (madeX, madeY) = (x + 3 * x, 3 * x);
        var direct = Sum(madeX, madeY);
        madeY = madeX + 1;
        return unchecked(direct * 1000000 + Sum(madeX, madeY) * 1000 + Sum(madeX, madeX + madeY) % 1000 + x * 2);
    }

    private static int Desktop(int x)
    {
        var a = unchecked((sbyte)(x * 51));
        var b = unchecked((short)(x * -7000));
        var c = unchecked((byte)(x * 60));
        var d = x + a + b;
        return a + b * 10 + c * 100 + d * 1000;
    }
}
