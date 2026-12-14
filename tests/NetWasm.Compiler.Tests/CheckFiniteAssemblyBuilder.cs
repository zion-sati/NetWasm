// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;
using System.Reflection.Emit;

namespace NetWasm.Compiler.Tests;

// An assembly whose EntryPoint.Outcome(int) passes ckfinite, which C# never emits, a NaN (input 0), an infinity (1 and
// 2, either sign) or input + 0.5, in a method of its own, Finite. It returns the finite value truncated, or for the
// exception ckfinite throws, "<type full name>|<message>|Finite" when the first frame of its trace names that method
// (that frame's line when not). EntryPoint.Run(int) writes the outcome of each input from 0 to 3 on a line.
internal static class CheckFiniteAssemblyBuilder
{
    public const int Inputs = 4;

    public static byte[] Build()
    {
        var assembly = new PersistedAssemblyBuilder(new AssemblyName("CheckFinite"), typeof(object).Assembly);
        var module = assembly.DefineDynamicModule("CheckFinite.dll");
        var type = module.DefineType("EntryPoint", TypeAttributes.Public | TypeAttributes.Abstract | TypeAttributes.Sealed);

        var finite = type.DefineMethod("Finite", MethodAttributes.Private | MethodAttributes.Static, typeof(double),
            [typeof(double)]);
        finite.SetImplementationFlags(MethodImplAttributes.NoInlining);
        var code = finite.GetILGenerator();
        code.Emit(OpCodes.Ldarg_0);
        code.Emit(OpCodes.Ckfinite);
        code.Emit(OpCodes.Ret);

        var outcome = Outcome(type, finite, Describe(type));

        var run = type.DefineMethod("Run", MethodAttributes.Public | MethodAttributes.Static, typeof(int), [typeof(int)]);
        code = run.GetILGenerator();
        var input = code.DeclareLocal(typeof(int));
        Label loop = code.DefineLabel(), test = code.DefineLabel();
        code.Emit(OpCodes.Ldc_I4_0);
        code.Emit(OpCodes.Stloc, input);
        code.Emit(OpCodes.Br, test);
        code.MarkLabel(loop);
        code.Emit(OpCodes.Ldloc, input);
        code.Emit(OpCodes.Call, outcome);
        code.Emit(OpCodes.Call, typeof(Console).GetMethod(nameof(Console.WriteLine), [typeof(string)])!);
        code.Emit(OpCodes.Ldloc, input);
        code.Emit(OpCodes.Ldc_I4_1);
        code.Emit(OpCodes.Add);
        code.Emit(OpCodes.Stloc, input);
        code.MarkLabel(test);
        code.Emit(OpCodes.Ldloc, input);
        code.Emit(OpCodes.Ldc_I4, Inputs);
        code.Emit(OpCodes.Blt, loop);
        code.Emit(OpCodes.Ldarg_0);
        code.Emit(OpCodes.Ret);

        type.CreateType();
        using var stream = new MemoryStream();
        assembly.Save(stream);
        return stream.ToArray();
    }

    private static MethodBuilder Outcome(TypeBuilder type, MethodBuilder finite, MethodBuilder describe)
    {
        var outcome = type.DefineMethod("Outcome", MethodAttributes.Public | MethodAttributes.Static, typeof(string),
            [typeof(int)]);
        var code = outcome.GetILGenerator();
        var value = code.DeclareLocal(typeof(double));
        var truncated = code.DeclareLocal(typeof(int));
        var result = code.DeclareLocal(typeof(string));
        Label notNaN = code.DefineLabel(), notPositive = code.DefineLabel(), notNegative = code.DefineLabel(),
            check = code.DefineLabel(), end = code.DefineLabel();
        code.Emit(OpCodes.Ldarg_0);
        code.Emit(OpCodes.Brtrue, notNaN);
        code.Emit(OpCodes.Ldc_R8, double.NaN);
        code.Emit(OpCodes.Stloc, value);
        code.Emit(OpCodes.Br, check);
        code.MarkLabel(notNaN);
        code.Emit(OpCodes.Ldarg_0);
        code.Emit(OpCodes.Ldc_I4_1);
        code.Emit(OpCodes.Bne_Un, notPositive);
        code.Emit(OpCodes.Ldc_R8, double.PositiveInfinity);
        code.Emit(OpCodes.Stloc, value);
        code.Emit(OpCodes.Br, check);
        code.MarkLabel(notPositive);
        code.Emit(OpCodes.Ldarg_0);
        code.Emit(OpCodes.Ldc_I4_2);
        code.Emit(OpCodes.Bne_Un, notNegative);
        code.Emit(OpCodes.Ldc_R8, double.NegativeInfinity);
        code.Emit(OpCodes.Stloc, value);
        code.Emit(OpCodes.Br, check);
        code.MarkLabel(notNegative);
        code.Emit(OpCodes.Ldarg_0);
        code.Emit(OpCodes.Conv_R8);
        code.Emit(OpCodes.Ldc_R8, 0.5);
        code.Emit(OpCodes.Add);
        code.Emit(OpCodes.Stloc, value);
        code.MarkLabel(check);
        code.BeginExceptionBlock();
        code.Emit(OpCodes.Ldloc, value);
        code.Emit(OpCodes.Call, finite);
        code.Emit(OpCodes.Conv_I4);
        code.Emit(OpCodes.Stloc, truncated);
        code.Emit(OpCodes.Ldloca, truncated);
        code.Emit(OpCodes.Call, typeof(int).GetMethod(nameof(int.ToString), Type.EmptyTypes)!);
        code.Emit(OpCodes.Stloc, result);
        code.Emit(OpCodes.Leave, end);
        code.BeginCatchBlock(typeof(Exception));
        code.Emit(OpCodes.Call, describe);
        code.Emit(OpCodes.Stloc, result);
        code.Emit(OpCodes.Leave, end);
        code.EndExceptionBlock();
        code.MarkLabel(end);
        code.Emit(OpCodes.Ldloc, result);
        code.Emit(OpCodes.Ret);
        return outcome;
    }

    // "<type full name>|<message>|Finite", or the trace's first line in place of Finite when it does not name it.
    private static MethodBuilder Describe(TypeBuilder type)
    {
        var describe = type.DefineMethod("Describe", MethodAttributes.Private | MethodAttributes.Static, typeof(string),
            [typeof(Exception)]);
        var code = describe.GetILGenerator();
        var line = code.DeclareLocal(typeof(string));
        var named = code.DefineLabel();
        var concat = typeof(string).GetMethod(nameof(string.Concat), [typeof(string), typeof(string), typeof(string)])!;
        code.Emit(OpCodes.Ldarg_0);
        code.Emit(OpCodes.Callvirt, typeof(Exception).GetProperty(nameof(Exception.StackTrace))!.GetMethod!);
        code.Emit(OpCodes.Ldc_I4_S, (sbyte)'\n');
        code.Emit(OpCodes.Ldc_I4_0);
        code.Emit(OpCodes.Callvirt, typeof(string).GetMethod(nameof(string.Split), [typeof(char), typeof(StringSplitOptions)])!);
        code.Emit(OpCodes.Ldc_I4_0);
        code.Emit(OpCodes.Ldelem_Ref);
        code.Emit(OpCodes.Stloc, line);
        code.Emit(OpCodes.Ldloc, line);
        code.Emit(OpCodes.Ldstr, "Finite");
        code.Emit(OpCodes.Callvirt, typeof(string).GetMethod(nameof(string.Contains), [typeof(string)])!);
        code.Emit(OpCodes.Brfalse, named);
        code.Emit(OpCodes.Ldstr, "Finite");
        code.Emit(OpCodes.Stloc, line);
        code.MarkLabel(named);
        code.Emit(OpCodes.Ldarg_0);
        code.Emit(OpCodes.Callvirt, typeof(object).GetMethod(nameof(GetType))!);
        code.Emit(OpCodes.Callvirt, typeof(Type).GetProperty(nameof(Type.FullName))!.GetMethod!);
        code.Emit(OpCodes.Ldstr, "|");
        code.Emit(OpCodes.Ldarg_0);
        code.Emit(OpCodes.Callvirt, typeof(Exception).GetProperty(nameof(Exception.Message))!.GetMethod!);
        code.Emit(OpCodes.Call, concat);
        code.Emit(OpCodes.Ldstr, "|");
        code.Emit(OpCodes.Ldloc, line);
        code.Emit(OpCodes.Call, concat);
        code.Emit(OpCodes.Ret);
        return describe;
    }
}
