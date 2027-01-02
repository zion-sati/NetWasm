// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.Loader;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// `for (nint i = start; i < end; i++)` over arrays, with i as the index itself, which IL allows and C# converts first, and the
// same with a nuint. The loops nwc rewrites when an int counts them stay as they are, and an index is checked with all its
// bits: one above 2^32 whose low half is inside the array throws in a 64-bit program. Desktop .NET gives the expected values:
// it runs the same loops for a 64-bit program, and for a 32-bit one those counted in an int or a uint.
// The loops counted in an sbyte, which each store cuts, start over at -128 before the array ends, and throw there.
public sealed class LoopsCountedInANativeIntCompilationTests
{
    private const int Length = 150;
    private const long High = 1L << 32;

    private static readonly (string Name, Action<ILGenerator> Body)[] Loops =
    [
        ("Loaded", static code => Add(code)),
        ("Checked", static code => { code.Emit(OpCodes.Ldloc_1); Element(code); code.Emit(OpCodes.Add_Ovf); code.Emit(OpCodes.Stloc_1); }),
        ("Stored", static code =>
        {
            Target(code); Element(code); code.Emit(OpCodes.Ldc_I4_3); code.Emit(OpCodes.Mul); code.Emit(OpCodes.Stelem_I4);
        }),
        ("Filled", static code => { Target(code); code.Emit(OpCodes.Ldc_I4_7); code.Emit(OpCodes.Stelem_I4); }),
        ("Copied", static code => { Target(code); Element(code); code.Emit(OpCodes.Stelem_I4); }),
        ("Chosen", static code =>
        {
            var next = code.DefineLabel();
            Element(code); code.Emit(OpCodes.Ldc_I4_0); code.Emit(OpCodes.Ble, next);
            Add(code);
            code.MarkLabel(next);
        }),
        (Stepped, static code => { Target(code); Element(code); code.Emit(OpCodes.Stelem_I4); }),
    ];

    // The loop that goes on by its last argument, until it is at the end.
    private const string Stepped = "Stepped";

    private static readonly (long Start, long End, long Step)[] Ranges =
    [
        (0, 0, 1), (0, 5, 1), (0, Length, 1),
        (0, Length + 9, 1),
        (0, High + 5, 1), (High, High + 5, 1), (High + 3, High + 5, 1), (3 - High, 5, 1),
        (0, 3 * (High + 1), High + 1),
        (-2, 5, 1), (2, -2, -1),
    ];

    private static readonly Counting Native = new(typeof(nint), OpCodes.Conv_I, OpCodes.Blt);
    private static readonly Counting NativeUnsigned = new(typeof(nuint), OpCodes.Conv_U, OpCodes.Blt_Un);
    private static readonly Counting Int = new(typeof(int), OpCodes.Conv_I4, OpCodes.Blt);
    private static readonly Counting UInt = new(typeof(uint), OpCodes.Conv_U4, OpCodes.Blt_Un);
    private static readonly Counting SByte = Int with { Counter = typeof(sbyte) };

    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.Oz)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.Oz)]
    public void EachLoopStaysAsItIsAndMatchesDesktop(WasmTarget target, FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var path = Build(assets, "NativeCounters", Native, NativeUnsigned);
        var expected = Desktop(target == WasmTarget.Wasm64 ? path : Build(assets, "IntCounters", Int, UInt));

        var result = NetWasmCompiler.Compile(new(path, [assets.CoreLib], "Counters.EntryPoint", "Run", [],
            Target: target, Optimization: optimization,
            ReferenceAssemblyAliases: ImmutableDictionary<string, string>.Empty.Add("System.Private.CoreLib", "NetWasm.CoreLib")));

        var loops = result.Program.Methods.Values.Where(static method => Loops.Any(loop =>
            method.Method.Definition.Name.StartsWith(loop.Name, StringComparison.Ordinal))).ToArray();
        Assert.True(loops.Length >= expected.Length, $"{loops.Length} loops");
        // Neither vectors nor a helper that fills, copies or adds up.
        Assert.All(loops, static loop => Assert.DoesNotContain(loop.Body.Instructions, static instruction => instruction.Operand is CilOperand.MethodInstance));
        for (var input = 0; input < expected.Length; input++)
        {
            var value = CompilerTestSupport.ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, input, target, result.StaticDataEnd);
            Assert.Equal((input, expected[input]), (input, value));
        }
    }

    private static int[] Desktop(string path)
    {
        var context = new AssemblyLoadContext("Counters.Desktop", isCollectible: true);
        try
        {
            using var stream = File.OpenRead(path);
            var run = context.LoadFromStream(stream).GetType("Counters.EntryPoint")!.GetMethod("Run")!;
            return [.. Enumerable.Range(0, 3 * Loops.Length).Select(input => (int)run.Invoke(null, [input])!)];
        }
        finally
        {
            context.Unload();
        }
    }

    // static int Run(int input): the loop numbered input, signed ones first and those counted in an sbyte last, over each range.
    private static string Build(TestAssets assets, string name, Counting signed, Counting unsigned)
    {
        var assembly = new PersistedAssemblyBuilder(new AssemblyName(name), typeof(object).Assembly);
        var entry = assembly.DefineDynamicModule(name + ".dll")
            .DefineType("Counters.EntryPoint", TypeAttributes.Public | TypeAttributes.Abstract | TypeAttributes.Sealed);
        var loops = new[] { (Counting: signed, Suffix: "Signed"), (Counting: unsigned, Suffix: "Unsigned"), (Counting: SByte, Suffix: "Small") }
            .SelectMany(kind => Loops.Select(loop => (
                Method: Loop(entry, loop.Name + kind.Suffix, kind.Counting, loop.Name == Stepped, loop.Body), kind.Counting.Convert))).ToArray();
        var range = Range(entry, loops);
        var code = entry.DefineMethod("Run", MethodAttributes.Public | MethodAttributes.Static, typeof(int), [typeof(int)]).GetILGenerator();
        code.Emit(OpCodes.Ldc_I4_0);
        foreach (var (start, end, step) in Ranges)
        {
            code.Emit(OpCodes.Ldc_I4, 31); code.Emit(OpCodes.Mul);
            code.Emit(OpCodes.Ldarg_0); code.Emit(OpCodes.Ldc_I8, start); code.Emit(OpCodes.Ldc_I8, end); code.Emit(OpCodes.Ldc_I8, step);
            code.Emit(OpCodes.Call, range); code.Emit(OpCodes.Add);
        }
        code.Emit(OpCodes.Ret);
        entry.CreateType();
        var path = Path.Combine(assets.Directory, name + ".dll");
        assembly.Save(path);
        return path;
    }

    // static int Loop(int[] from, int[] to, T start, T end, T step): the sum its body makes.
    private static MethodBuilder Loop(TypeBuilder entry, string name, Counting counting, bool stepped, Action<ILGenerator> body)
    {
        var loop = Method(entry, name, [typeof(int[]), typeof(int[]), counting.Type, counting.Type, counting.Type]);
        var code = loop.GetILGenerator();
        code.DeclareLocal(counting.Counter);
        code.DeclareLocal(typeof(int));
        var (start, test) = (code.DefineLabel(), code.DefineLabel());
        code.Emit(OpCodes.Ldarg_2); code.Emit(OpCodes.Stloc_0); code.Emit(OpCodes.Br, test);
        code.MarkLabel(start);
        body(code);
        code.Emit(OpCodes.Ldloc_0);
        if (stepped) code.Emit(OpCodes.Ldarg_S, (byte)4); else code.Emit(OpCodes.Ldc_I4_1);
        code.Emit(OpCodes.Add); code.Emit(OpCodes.Stloc_0);
        code.MarkLabel(test);
        code.Emit(OpCodes.Ldloc_0); code.Emit(OpCodes.Ldarg_3); code.Emit(stepped ? OpCodes.Bne_Un : counting.Less, start);
        code.Emit(OpCodes.Ldloc_1); code.Emit(OpCodes.Ret);
        return loop;
    }

    // static int Range(int loop, long start, long end, long step): the loop over -4, -3, .., mixing its sum, whether its index
    // was out of range, and what it stored until then.
    private static MethodBuilder Range(TypeBuilder entry, (MethodBuilder Method, OpCode Convert)[] loops)
    {
        var range = Method(entry, "Range", [typeof(int), typeof(long), typeof(long), typeof(long)]);
        var code = range.GetILGenerator();
        var (from, to) = (code.DeclareLocal(typeof(int[])), code.DeclareLocal(typeof(int[])));
        var (mixed, index) = (code.DeclareLocal(typeof(int)), code.DeclareLocal(typeof(int)));
        foreach (var array in new[] { from, to })
        {
            code.Emit(OpCodes.Ldc_I4, Length); code.Emit(OpCodes.Newarr, typeof(int)); code.Emit(OpCodes.Stloc, array);
        }
        Each(code, index, () =>
        {
            code.Emit(OpCodes.Ldloc, from); code.Emit(OpCodes.Ldloc, index);
            code.Emit(OpCodes.Ldloc, index); code.Emit(OpCodes.Ldc_I4_4); code.Emit(OpCodes.Sub); code.Emit(OpCodes.Stelem_I4);
        });
        code.BeginExceptionBlock();
        for (var number = 0; number < loops.Length; number++)
        {
            var next = code.DefineLabel();
            var convert = loops[number].Convert;
            code.Emit(OpCodes.Ldarg_0); code.Emit(OpCodes.Ldc_I4, number); code.Emit(OpCodes.Bne_Un, next);
            code.Emit(OpCodes.Ldloc, from); code.Emit(OpCodes.Ldloc, to);
            code.Emit(OpCodes.Ldarg_1); code.Emit(convert); code.Emit(OpCodes.Ldarg_2); code.Emit(convert); code.Emit(OpCodes.Ldarg_3); code.Emit(convert);
            code.Emit(OpCodes.Call, loops[number].Method); code.Emit(OpCodes.Stloc, mixed);
            code.MarkLabel(next);
        }
        code.BeginCatchBlock(typeof(IndexOutOfRangeException));
        code.Emit(OpCodes.Pop); code.Emit(OpCodes.Ldc_I4, 1_000_003); code.Emit(OpCodes.Stloc, mixed);
        code.EndExceptionBlock();
        Each(code, index, () =>
        {
            code.Emit(OpCodes.Ldloc, mixed); code.Emit(OpCodes.Ldc_I4, 31); code.Emit(OpCodes.Mul);
            code.Emit(OpCodes.Ldloc, to); code.Emit(OpCodes.Ldloc, index); code.Emit(OpCodes.Ldelem_I4);
            code.Emit(OpCodes.Add); code.Emit(OpCodes.Stloc, mixed);
        });
        code.Emit(OpCodes.Ldloc, mixed); code.Emit(OpCodes.Ret);
        return range;
    }

    private static void Each(ILGenerator code, LocalBuilder index, Action body)
    {
        var start = code.DefineLabel();
        code.Emit(OpCodes.Ldc_I4_0); code.Emit(OpCodes.Stloc, index);
        code.MarkLabel(start);
        body();
        code.Emit(OpCodes.Ldloc, index); code.Emit(OpCodes.Ldc_I4_1); code.Emit(OpCodes.Add); code.Emit(OpCodes.Stloc, index);
        code.Emit(OpCodes.Ldloc, index); code.Emit(OpCodes.Ldc_I4, Length); code.Emit(OpCodes.Blt, start);
    }

    private static MethodBuilder Method(TypeBuilder entry, string name, Type[] parameters)
    {
        var method = entry.DefineMethod(name, MethodAttributes.Private | MethodAttributes.Static, typeof(int), parameters);
        method.SetImplementationFlags(MethodImplAttributes.NoInlining);
        return method;
    }

    // to[i], to store into.
    private static void Target(ILGenerator code)
    {
        code.Emit(OpCodes.Ldarg_1); code.Emit(OpCodes.Ldloc_0);
    }

    private static void Element(ILGenerator code)
    {
        code.Emit(OpCodes.Ldarg_0); code.Emit(OpCodes.Ldloc_0); code.Emit(OpCodes.Ldelem_I4);
    }

    // sum += from[i]
    private static void Add(ILGenerator code)
    {
        code.Emit(OpCodes.Ldloc_1); Element(code); code.Emit(OpCodes.Add); code.Emit(OpCodes.Stloc_1);
    }

    // The type of a counter's start, end and step, the conversion of a long to it, the branch taken where it is less, and the
    // type of the counter itself.
    private sealed record Counting(Type Type, OpCode Convert, OpCode Less)
    {
        public Type Counter { get; init; } = Type;
    }
}
