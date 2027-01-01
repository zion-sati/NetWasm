// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// A barebones module calls its own methods through the pointers `delegate* unmanaged` holds, with a table it defines and shows
// to no one.
public sealed class BarebonesFunctionPointerCompilationTests
{
    private const string Program = """
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;

        public unsafe struct Operation { public delegate* unmanaged<int, int, int> Run; public int Right; }

        public static unsafe class Entry
        {
            private static delegate* unmanaged<int, int, int> s_kept;

            [UnmanagedCallersOnly] private static int Plus(int left, int right) => left + right;
            [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })] private static int Minus(int left, int right) => left - right;
            [UnmanagedCallersOnly(EntryPoint = "times")] private static int Times(int left, int right) => left * right;
            [UnmanagedCallersOnly] private static double Half(double value) => value / 2;
            [UnmanagedCallersOnly] private static long Wide(long value, float other) => value + (long)other;
            [UnmanagedCallersOnly] private static void Store(int* target, int value) => *target = value;
            [UnmanagedCallersOnly] private static int Down(int value) => value <= 0 ? 0 : value + Next()(value - 1);
            [UnmanagedCallersOnly] private static int Order(int* left, int* right) => *right < *left ? -1 : *left < *right ? 1 : 0;

            private static int Twice(int value) => value * 2;
            private static delegate* unmanaged<int, int> Next() => &Down;

            private static void Sort(int* values, int count, delegate* unmanaged<int*, int*, int> order)
            {
                for (int i = 1; i < count; i++)
                    for (int j = i; j > 0 && order(values + j, values + j - 1) < 0; j--)
                    {
                        int value = values[j];
                        values[j] = values[j - 1];
                        values[j - 1] = value;
                    }
            }

            [UnmanagedCallersOnly(EntryPoint = "table")]
            public static int Table(int index)
            {
                Operation* operations = stackalloc Operation[3];
                operations[0] = new Operation { Run = &Plus, Right = 10 };
                operations[1] = new Operation { Run = (delegate* unmanaged<int, int, int>)(delegate* unmanaged[Cdecl]<int, int, int>)&Minus, Right = 20 };
                operations[2] = new Operation { Run = &Times, Right = 30 };
                return operations[index].Run(7, operations[index].Right);
            }

            [UnmanagedCallersOnly(EntryPoint = "kept")]
            public static int Kept(int input)
            {
                if (input != 0) s_kept = &Plus;
                return s_kept(input, 1);
            }

            [UnmanagedCallersOnly(EntryPoint = "kinds")]
            public static double Kinds(int input)
            {
                delegate* unmanaged<double, double> half = &Half;
                delegate* unmanaged<long, float, long> wide = &Wide;
                delegate* unmanaged<int*, int, void> store = &Store;
                int stored;
                store(&stored, input);
                return half(stored) + wide(1L << 33, input) / (1L << 32);
            }

            [UnmanagedCallersOnly(EntryPoint = "same")]
            public static int Same(int input)
            {
                delegate* unmanaged<int, int, int> plus = &Plus, times = &Times;
                return (plus == (delegate* unmanaged<int, int, int>)&Plus ? 1 : 0) + (plus == times ? 2 : 0) + (plus == null ? 4 : 0);
            }

            [UnmanagedCallersOnly(EntryPoint = "wrong")]
            public static int Wrong(int input) => ((delegate* unmanaged<int, int>)(void*)(delegate* unmanaged<int, int, int>)&Plus)(input);

            [UnmanagedCallersOnly(EntryPoint = "past")]
            public static int Past(int input) => ((delegate* unmanaged<int, int>)input)(input);

            [UnmanagedCallersOnly(EntryPoint = "down")]
            public static int DownFrom(int input) => Next()(input);

            [UnmanagedCallersOnly(EntryPoint = "managed")]
            public static int Managed(int input)
            {
                delegate*<int, int> twice = &Twice;
                return input == 0 ? ((delegate*<int, int>)null)(1) : twice(input);
            }

            [UnmanagedCallersOnly(EntryPoint = "sorted")]
            public static int Sorted(int seed)
            {
                int* values = stackalloc int[5];
                for (int i = 0; i < 5; i++) values[i] = (i * 3 + seed) % 5;
                Sort(values, 5, &Order);
                int digits = 0;
                for (int i = 0; i < 5; i++) digits = digits * 10 + values[i];
                return digits;
            }
        }
        """;

    [Theory]
    [InlineData(FinalWasmOptimization.O0, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.Oz, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O0, WasmTarget.Wasm64)]
    [InlineData(FinalWasmOptimization.Oz, WasmTarget.Wasm64)]
    public void APointerCallsTheMethodItWasTakenFrom(FinalWasmOptimization optimization, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var compiled = Compile(assets, "BarebonesPointers", Program, optimization, target);

        var run = BarebonesModule.Call(compiled, assets.Directory,
            ["table", 0], ["table", 1], ["table", 2], ["kept", 5], ["kept", 0], ["kinds", 6], ["same", 1], ["wrong", 1], ["past", 1000],
            ["down", 100], ["managed", 21], ["managed", 0], ["sorted", 2]);

        // An empty pointer, one of another signature and one that is no method's address all trap.
        Assert.Equal(["17", "-13", "210", "6", "trap", "5", "1", "trap", "trap", "5050", "42", "trap", "43210"], run.Results);
        Assert.Empty(run.Imports);
        // A method without a name is only the program's.
        Assert.Equal(
        [
            "function down", "function kept", "function kinds", "function managed", "function past", "function same", "function sorted",
            "function table", "function times", "function wrong", "memory memory",
        ], run.Exports.Order(StringComparer.Ordinal));
    }

    // No method's address is taken here, so the pointers can only be null.
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void APointerThatNothingSetsIsNullAndTraps(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var compiled = Compile(assets, "BarebonesUnsetPointer", """
            using System.Runtime.InteropServices;

            public struct Pair { public int Left, Right; }

            public static unsafe class Entry
            {
                private static delegate*<int, int> s_number;
                private static delegate*<int, Pair> s_pair;

                [UnmanagedCallersOnly(EntryPoint = "number")] public static int Number(int input) => input > 0 && s_number == null ? input : s_number(input);
                [UnmanagedCallersOnly(EntryPoint = "pair")] public static int Second(int input) => input > 0 && s_pair == null ? input : s_pair(input).Right;
            }
            """, optimization, WasmTarget.Wasm32);

        Assert.Equal(["3", "trap", "4", "trap"], BarebonesModule.Call(compiled, assets.Directory,
            ["number", 3], ["number", 0], ["pair", 4], ["pair", 0]).Results);
    }

    // A call through a pointer the compiler can follow is direct, and the module then has no table.
    [Fact]
    public void AKnownPointerLeavesNoTable()
    {
        using var assets = TestAssets.Create();
        var compiled = Compile(assets, "BarebonesKnownPointer", """
            using System.Runtime.InteropServices;

            public static unsafe class Entry
            {
                [UnmanagedCallersOnly] private static int Add(int value) => value + 3;

                [UnmanagedCallersOnly(EntryPoint = "run")]
                public static int Run(int input)
                {
                    delegate* unmanaged<int, int> add = &Add;
                    return add(input);
                }
            }
            """, FinalWasmOptimization.Oz, WasmTarget.Wasm32);

        Assert.Equal("10", BarebonesModule.Run(compiled, assets.Directory, 7));
        Assert.Equal("10", BarebonesModule.RunInWasmtime(compiled, assets.Directory, 7));
        // 7 bytes more than the same sum in one function: Binaryen makes the call direct only after it inlines.
        Assert.InRange(compiled.ApplicationModule.Length, 1, 62);
    }

    private static CompilationResult Compile(
        TestAssets assets, string name, string source, FinalWasmOptimization optimization, WasmTarget target)
    {
        var library = assets.CompileBarebonesLibrary();
        return BarebonesModule.Compile(assets.CompileSourceWithoutCoreLib(name, source, library), [library], optimization, target);
    }
}
