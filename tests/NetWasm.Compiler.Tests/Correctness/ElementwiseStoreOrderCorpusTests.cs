// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Correctness;

// The vector loop makes all its stores before it reads the elements the loop
// folds, reads an element again at each store that uses it, and reads a copied
// one again once it ends. Where the iteration read the element before a store and
// both arrays are one object, that finds the stored value: the loop runs one
// iteration at a time, and two arrays, or an element read after the store, give
// desktop's answers as vectors.
public sealed class ElementwiseStoreOrderCorpusTests(CorrectnessTestRunner runner)
{
    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.ElementwiseStoreOrder;

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                var hash = 17;
                for (var size = 0; size <= 13; size++)
                {
                    int[] a = Ints(size, 3), b = Ints(size, 7), c = Ints(size, 11);
                    var s = (input & 1) == 0 ? a : b;
                    hash = Mix(hash, (input >> 1) switch
                    {
                        0 => FoldThenStore(s, a),
                        1 => CopyThenStores(s, a, c),
                        2 => StoreThenFoldBehind(s, a),
                        3 => StoreThenFoldAhead(s, a),
                        4 => CopyKept(s, a),
                        5 => StoreInValue(a, s),
                        6 => StoreThenFold(s, a),
                        _ => StoreThenStore(s, a, c),
                    });
                    for (var index = 0; index < size; index++) hash = Mix(Mix(Mix(hash, a[index]), b[index]), c[index]);
                }
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int FoldThenStore(int[] s, int[] t)
            {
                var sum = 0;
                for (var i = 0; i < s.Length; i++)
                {
                    sum += s[i] + 1;
                    t[i] = s[i] * 2;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CopyThenStores(int[] s, int[] t, int[] u)
            {
                for (var i = 0; i < s.Length; i++)
                {
                    var x = s[i];
                    t[i] = x + 1;
                    u[i] = x + 2;
                }
                return 0;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int StoreThenFoldBehind(int[] s, int[] t)
            {
                var sum = 0;
                for (var i = 1; i < s.Length; i++)
                {
                    t[i] = i * 100;
                    sum += s[i - 1] - 1;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int StoreThenFoldAhead(int[] s, int[] t)
            {
                var sum = 0;
                for (var i = 0; i < s.Length - 1; i++)
                {
                    t[i] = i * 100;
                    sum += s[i + 1] - 1;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CopyKept(int[] s, int[] t)
            {
                var x = -1;
                for (var i = 0; i < s.Length; i++)
                {
                    x = s[i];
                    t[i] = x * 5;
                }
                return x;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int StoreInValue(int[] s, int[] t)
            {
                for (var i = 0; i < s.Length; i++) t[i] = s[i] + (s[i] = i);
                return 0;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int StoreThenFold(int[] s, int[] t)
            {
                var sum = 0;
                for (var i = 0; i < s.Length; i++)
                {
                    t[i] = i * 3;
                    sum += s[i] + 1;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int StoreThenStore(int[] s, int[] t, int[] u)
            {
                for (var i = 0; i < s.Length; i++)
                {
                    t[i] = i * 3;
                    u[i] = s[i] + 1;
                }
                return 0;
            }

            private static int[] Ints(int size, int seed)
            {
                var data = new int[size];
                for (var index = 0; index < size; index++) data[index] = index * seed - 5;
                return data;
            }

            private static int Mix(int hash, int value) => unchecked(hash * 31 + value);

            public static int Trace() => 0;
        }
        """;

    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void ElementsReadBeforeAStoreKeepTheirValues(FinalWasmOptimization optimization) =>
        runner.Run(new(
            "ElementwiseStoreOrderCorpus" + optimization,
            "NetWasm.Correctness.ElementwiseStoreOrder",
            Source,
            [.. Enumerable.Range(0, 16)])
        {
            Optimization = optimization,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
        });

    // The loops still have their vector form, which two different arrays take; StoreInValue, which reads the array it
    // then stores into, has none.
    [Fact]
    public void LoopsOverDifferentArraysRunAsVectorsAtO3()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("ElementwiseStoreOrder", Source);

        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "NetWasm.Correctness.ElementwiseStoreOrder.EntryPoint", "Run", [],
            Optimization: FinalWasmOptimization.O3));

        Assert.Equal(
            ["CopyKept", "CopyThenStores", "FoldThenStore", "Ints", "StoreThenFold", "StoreThenFoldAhead", "StoreThenFoldBehind", "StoreThenStore"],
            result.Program.Methods.Values
                .Where(static method => method.Method.DeclaringType.FullName == "NetWasm.Correctness.ElementwiseStoreOrder.EntryPoint" &&
                    method.Body.Instructions.Any(static instruction => instruction.Operand is CilOperand.MethodInstance
                    {
                        Value: { DeclaringType.FullName: "System.Runtime.Intrinsics.Vector128", Definition.Name: "StoreUnsafe" },
                    }))
                .Select(static method => method.Method.Definition.Name)
                .Order(StringComparer.Ordinal));
    }
}
