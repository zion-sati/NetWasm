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
    // fields; the non-generic twin below names them by their definitions.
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

            // A call, which could collect, between the local's clear and its return. (A static field read could too,
            // through its class constructor, but one nothing writes folds to its value.)
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Twice(int x) => x * 2;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Outer<int> MakeCalling(int x)
            {
                Outer<int> value = default;
                value.Y = Twice(x);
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

    // The same program with a non-generic struct, whose field accesses the decoder names by their definitions: its
    // lanes read and write each field as the generic one's do.
    [Theory]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.Oz, WasmTarget.Wasm64)]
    [InlineData(FinalWasmOptimization.O1, WasmTarget.Wasm32)]
    public void FieldsOfANonGenericStructWithAStructFieldReadTheirLanes(FinalWasmOptimization optimization, WasmTarget target)
    {
        var source = NestedSource.Replace("Outer<T>", "Outer", StringComparison.Ordinal)
            .Replace("Outer<int>", "Outer", StringComparison.Ordinal)
            .Replace("public T X;", "public int X;", StringComparison.Ordinal);
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource($"ReturnLaneNonGeneric_{optimization}_{target}", source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: target, Optimization: optimization));

        Assert.Equal(DesktopNested(4), ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 4, target, result.StaticDataEnd));
    }

    // An object initializer builds a struct in a temporary, field by field, only to pass it whole to a call that takes
    // it by its fields: the temporary lives in the call's argument lanes. The struct is not generic, so its field
    // stores name the fields by their definitions.
    private const string BuiltArgumentSource = """
        using System.Runtime.CompilerServices;

        public struct Pair
        {
            public int A;
            public short B;
        }

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Sum(Pair value) => value.A * 10 + value.B;

            public static int Run(int input) =>
                Sum(new Pair { A = input, B = 7 }) * 1000 + Sum(new Pair { A = 3, B = -2 });
        }
        """;

    [Theory]
    [InlineData(FinalWasmOptimization.None, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O1, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.Oz, WasmTarget.Wasm64)]
    public void ANonGenericStructBuiltForACallFillsItsArgumentLanes(FinalWasmOptimization optimization, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource($"BuiltArgument_{optimization}_{target}", BuiltArgumentSource);
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: target, Optimization: optimization));

        Assert.Equal((4 * 10 + 7) * 1000 + 3 * 10 - 2,
            ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 4, target, result.StaticDataEnd));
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
