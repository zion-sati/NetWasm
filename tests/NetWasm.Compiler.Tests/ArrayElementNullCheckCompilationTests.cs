// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// Issue #330: a write through Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(array), index) after a branch on
// (uint)index < (uint)array.Length needs no null check, in a method of its own and in a loop; without the branch it
// keeps its check. The results match desktop's, out-of-range indices skipped.
public sealed class ArrayElementNullCheckCompilationTests
{
    private const string Source = """
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Put(int[] array, int index, int value)
            {
                if ((uint)index < (uint)array.Length) Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(array), index) = value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Fill(int[] array)
            {
                for (var i = 0; i < array.Length; i++)
                {
                    if ((uint)i < (uint)array.Length) Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(array), i) = i * 3;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Unguarded(int[] array, int index, int value) =>
                Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(array), index) = value;

            public static int Run(int input)
            {
                var array = new int[16];
                Fill(array);
                for (var i = -2; i < array.Length + 2; i++) Put(array, i, array[(i + 16) % 16] + i * input);
                Unguarded(array, input % 16, 7);
                var hash = 17;
                foreach (var value in array) hash = hash * 31 + value;
                return hash;
            }
        }
        """;

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void ABoundedElementWriteNeedsNoNullCheckAtO3(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource($"ArrayElementNullCheck_{target}", Source);

        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: target, Optimization: FinalWasmOptimization.O3));

        Assert.True(ElementWritesProven(result, "Put"));
        Assert.True(ElementWritesProven(result, "Fill"));
        Assert.False(ElementWritesProven(result, "Unguarded"));
        foreach (var input in new[] { 0, 5, 21 })
        {
            Assert.Equal(Desktop(input), ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, input, target, result.StaticDataEnd));
        }
    }

    // Whether every element write each copy of the method keeps is proven non-null.
    private static bool ElementWritesProven(CompilationResult result, string name)
    {
        var writes = result.Program.Methods.Values
            .Where(method => method.Method.DeclaringType.FullName == "EntryPoint" && method.Method.Definition.Name == name)
            .SelectMany(static method => method.Body.Instructions
                .Where(static instruction => instruction.Operation == CilOperation.StoreObject)
                .Select(instruction => method.Body.ArrayBoundsProof?.NonNullOffsets.Contains(instruction.Offset) == true))
            .ToArray();
        Assert.NotEmpty(writes);
        return writes.All(static proven => proven);
    }

    private static int Desktop(int input)
    {
        var array = new int[16];
        for (var i = 0; i < array.Length; i++) array[i] = i * 3;
        for (var i = -2; i < array.Length + 2; i++)
        {
            if ((uint)i < (uint)array.Length) array[i] = array[(i + 16) % 16] + i * input;
        }
        array[input % 16] = 7;
        var hash = 17;
        foreach (var value in array) hash = hash * 31 + value;
        return hash;
    }
}
