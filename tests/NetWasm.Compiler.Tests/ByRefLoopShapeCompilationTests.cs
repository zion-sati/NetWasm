// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// The loop versioner reads a span loop's shape before it copies the loop: where the counter starts, how it steps, how
// each Unsafe.Add reaches its index, and whether the reference is a local, a parameter or an instance method's
// argument. Each loop here takes one of the shapes it does not copy, or copies with a conversion or a copy of the
// counter between; each still computes what desktop computes.
public sealed class ByRefLoopShapeCompilationTests
{
    internal const string Source = """
        using System;
        using System.Runtime.CompilerServices;

        public sealed class Holder
        {
            // The reference is the second argument of an instance method.
            [MethodImpl(MethodImplOptions.NoInlining)]
            public int Instance(ref int first, int count)
            {
                var total = 0;
                for (var index = 0; index < count; index++) total ^= Unsafe.Add(ref first, index);
                return total;
            }
        }

        public static class Shapes
        {
            // The counter is a parameter: no constant is stored into it before the loop.
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int FromParameter(ref int first, int start, int count)
            {
                var total = 0;
                for (; start < count; start++) total += Unsafe.Add(ref first, start);
                return total;
            }

            // The counter starts at a value two paths join on.
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Joined(ref int first, int count, bool skip)
            {
                var total = 0;
                for (var index = skip ? 1 : 0; index < count; index++) total += Unsafe.Add(ref first, index) * 3;
                return total;
            }

            // A native counter stepped by a native one.
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int NativeStep(ref int first, nint count)
            {
                var total = 0;
                for (nint index = 0; index < count; index += (nint)1) total += Unsafe.Add(ref first, index) ^ 5;
                return total;
            }

            // An unsigned native index from the counter.
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Unsigned(ref int first, int count)
            {
                var total = 0;
                for (var index = 0; index < count; index++) total += Unsafe.Add(ref first, (nuint)(uint)index);
                return total;
            }

            // A copy of the counter as the index.
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Copied(ref int first, int count)
            {
                var total = 0;
                for (var index = 0; index < count; index++)
                {
                    var copy = index;
                    total += Unsafe.Add(ref first, copy) << 1;
                }
                return total;
            }

            // An index from another local, the same each time round.
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Other(ref int first, int count, int fixedIndex)
            {
                var total = 0;
                for (var index = 0; index < count; index++) total += Unsafe.Add(ref first, fixedIndex) + index;
                return total;
            }

            // A native index one behind a native counter.
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int NativeBehind(ref int first, nint count)
            {
                var total = 0;
                for (nint index = 1; index < count; index++) total += Unsafe.Add(ref first, index - (nint)1) * 7;
                return total;
            }
        }

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                var values = new int[] { input, 2, 3, 5, 8, 13, 21, 34 };
                ref var first = ref values[0];
                return new Holder().Instance(ref first, values.Length) + Shapes.FromParameter(ref first, 1, values.Length) +
                    Shapes.Joined(ref first, values.Length, input > 100) + Shapes.NativeStep(ref first, values.Length) +
                    Shapes.Unsigned(ref first, values.Length) + Shapes.Copied(ref first, values.Length) +
                    Shapes.Other(ref first, values.Length, 3) + Shapes.NativeBehind(ref first, values.Length);
            }
        }
        """;

    [Theory]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm64)]
    [InlineData(FinalWasmOptimization.Oz, WasmTarget.Wasm32)]
    public void EachShapeComputesWhatDesktopComputes(FinalWasmOptimization optimization, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource($"ByRefLoopShapes_{optimization}_{target}", Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: target, Optimization: optimization));

        Assert.Equal(Desktop(7), ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 7, target, result.StaticDataEnd));
    }

    // More shapes the versioner leaves alone or copies: an int counter tested against a native bound (converted before
    // the bound), a struct method stepping from `this` (argument 0, no parameter), Unsafe.Add's pointer overload, a read
    // that ends a conditional reference's arm (the join follows the call), and a native counter cast to nuint.
    private const string UnsafeSource = """
        using System;
        using System.Runtime.CompilerServices;

        public struct Cell
        {
            public int Value;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public int Sum(int count)
            {
                var total = 0;
                for (var index = 0; index < count; index++) total += Unsafe.Add(ref this, index).Value;
                return total;
            }
        }

        public static unsafe class Shapes
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int AgainstNative(ref int first, nint count)
            {
                var total = 0;
                for (var index = 0; index < count; index++) total += Unsafe.Add(ref first, index) * 11;
                return total;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Pointer(int* first, int count)
            {
                var total = 0;
                for (var index = 0; index < count; index++) total += *(int*)Unsafe.Add<int>(first, index) - 1;
                return total;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int ConditionalReference(ref int first, int count)
            {
                var total = 0;
                for (var index = 0; index < count; index++) total += index < 6 ? ref Unsafe.Add(ref first, index) : ref first;
                return total;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int NativeAsUnsigned(ref int first, nint count)
            {
                var total = 0;
                for (nint index = 0; index < count; index++) total += Unsafe.Add(ref first, (nuint)index) + 1;
                return total;
            }
        }

        public static class EntryPoint
        {
            public static unsafe int Run(int input)
            {
                var values = new int[] { input, 2, 3, 5, 8, 13, 21, 34 };
                var cells = new Cell[values.Length];
                for (var index = 0; index < values.Length; index++) cells[index].Value = values[index] * 100;
                var pointer = 0;
                fixed (int* first = values) pointer = Shapes.Pointer(first, values.Length);
                ref var start = ref values[0];
                return cells[0].Sum(cells.Length) + Shapes.AgainstNative(ref start, values.Length) + pointer +
                    Shapes.ConditionalReference(ref start, values.Length) + Shapes.NativeAsUnsigned(ref start, values.Length);
            }
        }
        """;

    [Theory]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm64)]
    [InlineData(FinalWasmOptimization.Oz, WasmTarget.Wasm32)]
    public void UnsafeShapesComputeWhatDesktopComputes(FinalWasmOptimization optimization, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSourceWithCompiler($"ByRefLoopUnsafeShapes_{optimization}_{target}", UnsafeSource,
            TestAssets.RepositorySdkVersion, "latest", optimize: true, allowUnsafe: true);
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: target, Optimization: optimization));

        Assert.Equal(DesktopUnsafe(7), ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 7, target, result.StaticDataEnd));
    }

    // IL may leave a counter at the zero `.locals init` gives it, with no store before the jump into the loop: the scan
    // for its starting constant reaches the method's start, and the copy starts from the counter's value. IL may also
    // pass an int counter to Unsafe.Add's native int overload as it is (an argument coercion), or convert it to a native
    // int for the int overload, or convert a native int counter to the native int it already is; the versioner copies
    // none of these, and each computes what desktop computes.
    [Theory]
    [InlineData("Unstored", false, false, false, false)]
    [InlineData("IntForNative", true, false, true, false)]
    [InlineData("NativeForInt", true, true, false, false)]
    [InlineData("NativeConverted", true, true, true, true)]
    public void ShapesOnlyILWritesComputeWhatDesktopComputes(string name, bool storesCounter, bool converts, bool nativeOverload,
        bool nativeCounter)
    {
        using var assets = TestAssets.Create();
        var path = ILLoop(assets, name, storesCounter, converts, nativeOverload, nativeCounter);

        foreach (var (optimization, target) in new[]
        {
            (FinalWasmOptimization.O3, WasmTarget.Wasm32), (FinalWasmOptimization.O3, WasmTarget.Wasm64),
            (FinalWasmOptimization.Oz, WasmTarget.Wasm32),
        })
        {
            var result = NetWasmCompiler.Compile(new(path, [assets.CoreLib], $"{name}.EntryPoint", "Run", [],
                Target: target, Optimization: optimization,
                ReferenceAssemblyAliases: ImmutableDictionary<string, string>.Empty.Add("System.Private.CoreLib", "NetWasm.CoreLib")));

            Assert.Equal(7 + 2 + 3 + 5, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 7, target,
                result.StaticDataEnd));
        }
    }

    // Sum(ref int first, int count) adds Unsafe.Add(ref first, index) for each index below count, and Run(input) sums
    // { input, 2, 3, 5 }.
    private static string ILLoop(TestAssets assets, string name, bool storesCounter, bool converts, bool nativeOverload,
        bool nativeCounter)
    {
        var assembly = new PersistedAssemblyBuilder(new AssemblyName(name), typeof(object).Assembly);
        var module = assembly.DefineDynamicModule($"{name}.dll");
        var type = module.DefineType($"{name}.EntryPoint", TypeAttributes.Public | TypeAttributes.Abstract | TypeAttributes.Sealed);
        var offsetType = nativeOverload ? typeof(nint) : typeof(int);
        var add = typeof(Unsafe).GetMethods().Single(method => method.Name == nameof(Unsafe.Add) &&
            method.GetParameters() is [{ ParameterType.IsByRef: true }, { ParameterType: var offset }] && offset == offsetType)
            .MakeGenericMethod(typeof(int));
        var sum = type.DefineMethod("Sum", MethodAttributes.Public | MethodAttributes.Static, typeof(int),
            [typeof(int).MakeByRefType(), typeof(int)]);
        var il = sum.GetILGenerator();
        var total = il.DeclareLocal(typeof(int));
        var index = il.DeclareLocal(nativeCounter ? typeof(nint) : typeof(int));
        var head = il.DefineLabel();
        var condition = il.DefineLabel();
        if (storesCounter)
        {
            il.Emit(OpCodes.Ldc_I4_0);
            if (nativeCounter) il.Emit(OpCodes.Conv_I);
            il.Emit(OpCodes.Stloc, index);
        }
        il.Emit(OpCodes.Br, condition);
        il.MarkLabel(head);
        il.Emit(OpCodes.Ldloc, total);
        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Ldloc, index);
        if (converts) il.Emit(OpCodes.Conv_I);
        il.Emit(OpCodes.Call, add);
        il.Emit(OpCodes.Ldind_I4);
        il.Emit(OpCodes.Add);
        il.Emit(OpCodes.Stloc, total);
        il.Emit(OpCodes.Ldloc, index);
        il.Emit(OpCodes.Ldc_I4_1);
        il.Emit(OpCodes.Add);
        il.Emit(OpCodes.Stloc, index);
        il.MarkLabel(condition);
        il.Emit(OpCodes.Ldloc, index);
        il.Emit(OpCodes.Ldarg_1);
        il.Emit(OpCodes.Blt, head);
        il.Emit(OpCodes.Ldloc, total);
        il.Emit(OpCodes.Ret);
        var run = type.DefineMethod("Run", MethodAttributes.Public | MethodAttributes.Static, typeof(int), [typeof(int)]).GetILGenerator();
        var values = run.DeclareLocal(typeof(int[]));
        run.Emit(OpCodes.Ldc_I4_4);
        run.Emit(OpCodes.Newarr, typeof(int));
        run.Emit(OpCodes.Stloc, values);
        foreach (var (slot, value) in new[] { (1, 2), (2, 3), (3, 5) })
        {
            run.Emit(OpCodes.Ldloc, values);
            run.Emit(OpCodes.Ldc_I4, slot);
            run.Emit(OpCodes.Ldc_I4, value);
            run.Emit(OpCodes.Stelem_I4);
        }
        run.Emit(OpCodes.Ldloc, values);
        run.Emit(OpCodes.Ldc_I4_0);
        run.Emit(OpCodes.Ldarg_0);
        run.Emit(OpCodes.Stelem_I4);
        run.Emit(OpCodes.Ldloc, values);
        run.Emit(OpCodes.Ldc_I4_0);
        run.Emit(OpCodes.Ldelema, typeof(int));
        run.Emit(OpCodes.Ldc_I4_4);
        run.Emit(OpCodes.Call, sum);
        run.Emit(OpCodes.Ret);
        type.CreateType();
        var path = Path.Combine(assets.Directory, $"{name}.dll");
        assembly.Save(path);
        return path;
    }

    private static int DesktopUnsafe(int input)
    {
        int[] values = [input, 2, 3, 5, 8, 13, 21, 34];
        var sum = values.Sum();
        var conditional = values.Take(6).Sum() + 2 * values[0];
        return sum * 100 + sum * 11 + (sum - values.Length) + conditional + (sum + values.Length);
    }

    // The same loops, as desktop runs them.
    private static int Desktop(int input)
    {
        int[] values = [input, 2, 3, 5, 8, 13, 21, 34];
        var count = values.Length;
        int Sum(Func<int, int> each, int start = 0) => Enumerable.Range(start, count - start).Sum(each);
        var instance = values.Aggregate(0, static (total, value) => total ^ value);
        return instance + Sum(index => values[index], 1) + Sum(index => values[index] * 3) + Sum(index => values[index] ^ 5) +
            Sum(index => values[index]) + Sum(index => values[index] << 1) + Sum(index => values[3] + index) +
            Sum(index => values[index - 1] * 7, 1);
    }
}
