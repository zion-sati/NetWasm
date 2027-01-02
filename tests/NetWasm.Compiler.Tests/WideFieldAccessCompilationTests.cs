// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection;
using System.Reflection.Emit;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// Loops over a struct local that store or load eight bytes at the address of its first int field, which C# writes only
// through Unsafe.As, return what desktop .NET returns: the access reaches the second field too.
public sealed class WideFieldAccessCompilationTests
{
    private static readonly byte[] Image = Build();
    private static readonly int Desktop = (int)Assembly.Load(Image).GetType("WideAccess.EntryPoint")!.GetMethod("Run")!.Invoke(null, [12])!;

    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O0)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O1)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.Oz)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O3)]
    public void AccessesOverTwoFieldsMatchDesktop(WasmTarget target, FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var path = Path.Combine(assets.Directory, $"WideAccess_{target}_{optimization}.dll");
        File.WriteAllBytes(path, Image);

        var result = NetWasmCompiler.Compile(new(path, [assets.CoreLib], "WideAccess.EntryPoint", "Run", [], target,
            Optimization: optimization,
            ReferenceAssemblyAliases: ImmutableDictionary<string, string>.Empty.Add("System.Private.CoreLib", "NetWasm.CoreLib")));

        Assert.Equal(Desktop, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 12, target, result.StaticDataEnd));
    }

    private static byte[] Build()
    {
        var assembly = new PersistedAssemblyBuilder(new AssemblyName("WideAccess"), typeof(object).Assembly);
        var module = assembly.DefineDynamicModule("WideAccess.dll");
        var pair = module.DefineType("WideAccess.Pair", TypeAttributes.Public | TypeAttributes.Sealed | TypeAttributes.SequentialLayout,
            typeof(ValueType));
        var first = pair.DefineField("First", typeof(int), FieldAttributes.Public);
        var second = pair.DefineField("Second", typeof(int), FieldAttributes.Public);
        var entry = module.DefineType("WideAccess.EntryPoint", TypeAttributes.Public | TypeAttributes.Abstract | TypeAttributes.Sealed);
        // sum = sum * 3 + value.Second; where index % 3 == 1, *(long*)&value.First = (long)index << 32;
        var stores = DefineLoop(entry, "Stores", pair,
            (code, value, _, sum) =>
            {
                code.Emit(OpCodes.Ldloc, sum);
                code.Emit(OpCodes.Ldc_I4_3);
                code.Emit(OpCodes.Mul);
                code.Emit(OpCodes.Ldloca, value);
                code.Emit(OpCodes.Ldfld, second);
                code.Emit(OpCodes.Add);
                code.Emit(OpCodes.Stloc, sum);
            },
            (code, value, index, _) =>
            {
                code.Emit(OpCodes.Ldloca, value);
                code.Emit(OpCodes.Ldflda, first);
                code.Emit(OpCodes.Ldloc, index);
                code.Emit(OpCodes.Conv_I8);
                code.Emit(OpCodes.Ldc_I4, 32);
                code.Emit(OpCodes.Shl);
                code.Emit(OpCodes.Stobj, typeof(long));
            });
        // value.Second = value.Second * 3 + index; where index % 3 == 1, sum += (int)(*(long*)&value.First >> 32);
        var loads = DefineLoop(entry, "Loads", pair,
            (code, value, index, _) =>
            {
                code.Emit(OpCodes.Ldloca, value);
                code.Emit(OpCodes.Ldloca, value);
                code.Emit(OpCodes.Ldfld, second);
                code.Emit(OpCodes.Ldc_I4_3);
                code.Emit(OpCodes.Mul);
                code.Emit(OpCodes.Ldloc, index);
                code.Emit(OpCodes.Add);
                code.Emit(OpCodes.Stfld, second);
            },
            (code, value, _, sum) =>
            {
                code.Emit(OpCodes.Ldloc, sum);
                code.Emit(OpCodes.Ldloca, value);
                code.Emit(OpCodes.Ldflda, first);
                code.Emit(OpCodes.Ldobj, typeof(long));
                code.Emit(OpCodes.Ldc_I4, 32);
                code.Emit(OpCodes.Shr);
                code.Emit(OpCodes.Conv_I4);
                code.Emit(OpCodes.Add);
                code.Emit(OpCodes.Stloc, sum);
            });
        var run = entry.DefineMethod("Run", MethodAttributes.Public | MethodAttributes.Static, typeof(int), [typeof(int)]);
        var body = run.GetILGenerator();
        body.Emit(OpCodes.Ldarg_0);
        body.Emit(OpCodes.Call, stores);
        body.Emit(OpCodes.Ldc_I4, 31);
        body.Emit(OpCodes.Mul);
        body.Emit(OpCodes.Ldarg_0);
        body.Emit(OpCodes.Call, loads);
        body.Emit(OpCodes.Add);
        body.Emit(OpCodes.Ret);
        pair.CreateType();
        entry.CreateType();
        using var stream = new MemoryStream();
        assembly.Save(stream);
        return stream.ToArray();
    }

    // static int name(int count): for (index = 0; index < count; index++) { each; if (index % 3 == 1) some; } return sum;
    private static MethodBuilder DefineLoop(TypeBuilder entry, string name, Type pair,
        Action<ILGenerator, LocalBuilder, LocalBuilder, LocalBuilder> each, Action<ILGenerator, LocalBuilder, LocalBuilder, LocalBuilder> some)
    {
        var method = entry.DefineMethod(name, MethodAttributes.Private | MethodAttributes.Static, typeof(int), [typeof(int)]);
        method.SetImplementationFlags(MethodImplAttributes.NoInlining);
        var code = method.GetILGenerator();
        var (value, index, sum) = (code.DeclareLocal(pair), code.DeclareLocal(typeof(int)), code.DeclareLocal(typeof(int)));
        var (start, next, test) = (code.DefineLabel(), code.DefineLabel(), code.DefineLabel());
        code.Emit(OpCodes.Br, test);
        code.MarkLabel(start);
        each(code, value, index, sum);
        code.Emit(OpCodes.Ldloc, index);
        code.Emit(OpCodes.Ldc_I4_3);
        code.Emit(OpCodes.Rem);
        code.Emit(OpCodes.Ldc_I4_1);
        code.Emit(OpCodes.Bne_Un, next);
        some(code, value, index, sum);
        code.MarkLabel(next);
        code.Emit(OpCodes.Ldloc, index);
        code.Emit(OpCodes.Ldc_I4_1);
        code.Emit(OpCodes.Add);
        code.Emit(OpCodes.Stloc, index);
        code.MarkLabel(test);
        code.Emit(OpCodes.Ldloc, index);
        code.Emit(OpCodes.Ldarg_0);
        code.Emit(OpCodes.Blt, start);
        code.Emit(OpCodes.Ldloc, sum);
        code.Emit(OpCodes.Ret);
        return method;
    }
}
