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

// An int32 passed for a native int parameter below a struct argument (ECMA-335 III.1.6, which C# never writes), pushed
// on two paths, so it converts at the call: the coercion holds the struct in a local of its own type while it converts
// the int32 beneath it.
public sealed class ImplicitCoercionHeldStructCompilationTests
{
    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.None)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O3)]
    public void AStructAboveACoercedArgumentKeepsItsType(WasmTarget target, FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = new PersistedAssemblyBuilder(new AssemblyName("HeldStruct"), typeof(object).Assembly);
        var module = assembly.DefineDynamicModule("HeldStruct.dll");
        var pair = module.DefineType("HeldStruct.Pair", TypeAttributes.Public | TypeAttributes.Sealed | TypeAttributes.SequentialLayout,
            typeof(ValueType));
        var a = pair.DefineField("A", typeof(int), FieldAttributes.Public);
        var b = pair.DefineField("B", typeof(int), FieldAttributes.Public);
        var entry = module.DefineType("HeldStruct.EntryPoint", TypeAttributes.Public | TypeAttributes.Abstract | TypeAttributes.Sealed);
        var take = entry.DefineMethod("Take", MethodAttributes.Private | MethodAttributes.Static, typeof(int), [typeof(nint), pair]);
        take.SetImplementationFlags(MethodImplAttributes.NoInlining);
        var code = take.GetILGenerator();
        code.Emit(OpCodes.Ldarg_0);
        code.Emit(OpCodes.Conv_I4);
        code.Emit(OpCodes.Ldarga_S, (byte)1);
        code.Emit(OpCodes.Ldfld, a);
        code.Emit(OpCodes.Ldc_I4, 10);
        code.Emit(OpCodes.Mul);
        code.Emit(OpCodes.Add);
        code.Emit(OpCodes.Ldarga_S, (byte)1);
        code.Emit(OpCodes.Ldfld, b);
        code.Emit(OpCodes.Ldc_I4, 100);
        code.Emit(OpCodes.Mul);
        code.Emit(OpCodes.Add);
        code.Emit(OpCodes.Ret);
        var run = entry.DefineMethod("Run", MethodAttributes.Public | MethodAttributes.Static, typeof(int), [typeof(int)]);
        code = run.GetILGenerator();
        var value = code.DeclareLocal(pair);
        code.Emit(OpCodes.Ldloca_S, value);
        code.Emit(OpCodes.Ldarg_0);
        code.Emit(OpCodes.Stfld, a);
        code.Emit(OpCodes.Ldloca_S, value);
        code.Emit(OpCodes.Ldc_I4_5);
        code.Emit(OpCodes.Stfld, b);
        // The int32 argument where Take declares a native int, the input on one path and 3 on the other, then the struct.
        var other = code.DefineLabel();
        var join = code.DefineLabel();
        code.Emit(OpCodes.Ldarg_0);
        code.Emit(OpCodes.Brfalse_S, other);
        code.Emit(OpCodes.Ldarg_0);
        code.Emit(OpCodes.Br_S, join);
        code.MarkLabel(other);
        code.Emit(OpCodes.Ldc_I4_3);
        code.MarkLabel(join);
        code.Emit(OpCodes.Ldloc, value);
        code.Emit(OpCodes.Call, take);
        code.Emit(OpCodes.Ret);
        pair.CreateType();
        entry.CreateType();
        var path = Path.Combine(assets.Directory, $"HeldStruct_{target}_{optimization}.dll");
        assembly.Save(path);

        var result = NetWasmCompiler.Compile(new(path, [assets.CoreLib], "HeldStruct.EntryPoint", "Run", [], target,
            Optimization: optimization,
            ReferenceAssemblyAliases: ImmutableDictionary<string, string>.Empty.Add("System.Private.CoreLib", "NetWasm.CoreLib")));

        Assert.Equal(7 + 70 + 500, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 7, target, result.StaticDataEnd));
    }
}
