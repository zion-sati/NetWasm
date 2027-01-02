// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;
using System.Reflection.Emit;

namespace NetWasm.Compiler.Tests;

// An assembly whose methods each give a float64 where a float32 is declared and the reverse, which ECMA-335 III.1.6
// allows wherever a value is stored, passed or returned: locals, arguments, instance and static fields, an array's
// elements, memory behind an address, boxes, returns, and the arguments of call, callvirt, newobj and calli. The float64
// has digits a float32 drops, so a value that was not rounded shows.
internal static class FloatCoercionAssemblyBuilder
{
    public const string Name = "FloatCoercions";

    private static readonly Type[] Pair = [typeof(float), typeof(double), typeof(float)];

    public static byte[] Build()
    {
        var assembly = new PersistedAssemblyBuilder(new AssemblyName(Name), typeof(object).Assembly);
        var module = assembly.DefineDynamicModule(Name + ".dll");
        var holder = module.DefineType("Holder", TypeAttributes.Public);
        var single = holder.DefineField("Single", typeof(float), FieldAttributes.Public);
        var twice = holder.DefineField("Twice", typeof(double), FieldAttributes.Public);
        var filled = holder.DefineConstructor(MethodAttributes.Public, CallingConventions.Standard, [typeof(float), typeof(double)]);
        var code = filled.GetILGenerator();
        code.Emit(OpCodes.Ldarg_0);
        code.Emit(OpCodes.Call, typeof(object).GetConstructor(Type.EmptyTypes)!);
        code.Emit(OpCodes.Ldarg_0);
        code.Emit(OpCodes.Ldarg_1);
        code.Emit(OpCodes.Stfld, single);
        code.Emit(OpCodes.Ldarg_0);
        code.Emit(OpCodes.Ldarg_2);
        code.Emit(OpCodes.Stfld, twice);
        code.Emit(OpCodes.Ret);
        var mix = holder.DefineMethod("Mix", MethodAttributes.Public | MethodAttributes.Virtual, typeof(int), [typeof(double), typeof(float)]);
        code = mix.GetILGenerator();
        code.Emit(OpCodes.Ldarg_0);
        code.Emit(OpCodes.Ldfld, single);
        code.Emit(OpCodes.Ldarg_0);
        code.Emit(OpCodes.Ldfld, twice);
        Digits(code);
        code.Emit(OpCodes.Ldarg_1);
        code.Emit(OpCodes.Ldarg_2);
        Digits(code);
        code.Emit(OpCodes.Xor);
        code.Emit(OpCodes.Ret);
        holder.CreateType();

        var type = module.DefineType("EntryPoint", TypeAttributes.Public | TypeAttributes.Abstract | TypeAttributes.Sealed);
        var staticSingle = type.DefineField("s_single", typeof(float), FieldAttributes.Private | FieldAttributes.Static);
        var staticTwice = type.DefineField("s_twice", typeof(double), FieldAttributes.Private | FieldAttributes.Static);
        var three = type.DefineMethod("Three", MethodAttributes.Private | MethodAttributes.Static, typeof(int), Pair);
        code = three.GetILGenerator();
        code.Emit(OpCodes.Ldarg_0);
        code.Emit(OpCodes.Ldarg_1);
        Digits(code);
        code.Emit(OpCodes.Ldarg_2);
        code.Emit(OpCodes.Ldarg_1);
        Digits(code);
        code.Emit(OpCodes.Sub);
        code.Emit(OpCodes.Ret);
        var swap = type.DefineMethod("Swap", MethodAttributes.Private | MethodAttributes.Static, typeof(int), [typeof(float), typeof(double)]);
        code = swap.GetILGenerator();
        code.Emit(OpCodes.Ldarg_1);
        code.Emit(OpCodes.Ldarg_0);
        code.Emit(OpCodes.Starg, 1);
        code.Emit(OpCodes.Starg, 0);
        code.Emit(OpCodes.Ldarg_0);
        code.Emit(OpCodes.Ldarg_1);
        Digits(code);
        code.Emit(OpCodes.Ret);
        // Takes the boxes in a method of its own: desktop drops a box and an unbox side by side, and the rounding with them.
        var unbox = type.DefineMethod("Unbox", MethodAttributes.Private | MethodAttributes.Static, typeof(int), [typeof(object), typeof(object)]);
        unbox.SetImplementationFlags(MethodImplAttributes.NoInlining);
        code = unbox.GetILGenerator();
        code.Emit(OpCodes.Ldarg_0);
        code.Emit(OpCodes.Unbox_Any, typeof(float));
        code.Emit(OpCodes.Ldarg_1);
        code.Emit(OpCodes.Unbox_Any, typeof(double));
        Digits(code);
        code.Emit(OpCodes.Ret);
        var returnSingle = Method(type, "ReturnSingle", typeof(float), code => Float64(code, 0.1));
        var returnDouble = Method(type, "ReturnDouble", typeof(double), code => Float32(code, 0.2f));

        MethodBuilder[] positions =
        [
            Method(type, "Locals", typeof(int), code =>
            {
                var narrow = code.DeclareLocal(typeof(float));
                var wide = code.DeclareLocal(typeof(double));
                Float64(code, 0.1);
                code.Emit(OpCodes.Stloc, narrow);
                Float32(code, 0.2f);
                code.Emit(OpCodes.Stloc, wide);
                code.Emit(OpCodes.Ldloc, narrow);
                code.Emit(OpCodes.Ldloc, wide);
                Digits(code);
            }),
            Method(type, "Arguments", typeof(int), code =>
            {
                Float32(code, 0.3f);
                Float64(code, 0.7);
                code.Emit(OpCodes.Call, swap);
            }),
            Method(type, "Fields", typeof(int), code =>
            {
                code.Emit(OpCodes.Ldc_R4, 0f);
                code.Emit(OpCodes.Ldc_R8, 0d);
                code.Emit(OpCodes.Newobj, filled);
                code.Emit(OpCodes.Dup);
                code.Emit(OpCodes.Dup);
                Float64(code, 0.1);
                code.Emit(OpCodes.Stfld, single);
                Float32(code, 0.2f);
                code.Emit(OpCodes.Stfld, twice);
                Float64(code, 0.6);
                code.Emit(OpCodes.Stsfld, staticSingle);
                Float32(code, 0.7f);
                code.Emit(OpCodes.Stsfld, staticTwice);
                code.Emit(OpCodes.Ldsfld, staticSingle);
                code.Emit(OpCodes.Ldsfld, staticTwice);
                code.Emit(OpCodes.Callvirt, mix);
                code.Emit(OpCodes.Ldsfld, staticSingle);
                code.Emit(OpCodes.Ldsfld, staticTwice);
                Digits(code);
                code.Emit(OpCodes.Add);
            }),
            Method(type, "Returns", typeof(int), code =>
            {
                code.Emit(OpCodes.Ldarg_0);
                code.Emit(OpCodes.Call, returnSingle);
                code.Emit(OpCodes.Ldarg_0);
                code.Emit(OpCodes.Call, returnDouble);
                Digits(code);
            }),
            Method(type, "Elements", typeof(int), code => Elements(code, OpCodes.Stelem_R4, OpCodes.Stelem_R8)),
            Method(type, "TypedElements", typeof(int), code => Elements(code, null, null)),
            Method(type, "References", typeof(int), code => Memory(code, OpCodes.Stind_R4, OpCodes.Stind_R8)),
            Method(type, "Objects", typeof(int), code => Memory(code, null, null)),
            Method(type, "Boxes", typeof(int), code =>
            {
                Float64(code, 0.1);
                code.Emit(OpCodes.Box, typeof(float));
                Float32(code, 0.2f);
                code.Emit(OpCodes.Box, typeof(double));
                code.Emit(OpCodes.Call, unbox);
            }),
            Method(type, "Calls", typeof(int), code =>
            {
                Float64(code, 0.1);
                Float32(code, 0.2f);
                Float64(code, 0.3);
                code.Emit(OpCodes.Call, three);
            }),
            // The first argument comes from two paths, beneath two that are converted as well.
            Method(type, "ChosenArgument", typeof(int), code =>
            {
                Chosen(code);
                Float32(code, 0.2f);
                Float64(code, 0.3);
                code.Emit(OpCodes.Call, three);
            }),
            Method(type, "InstanceCalls", typeof(int), code =>
            {
                Float64(code, 0.1);
                Float32(code, 0.2f);
                code.Emit(OpCodes.Newobj, filled);
                Float32(code, 0.3f);
                Float64(code, 0.7);
                code.Emit(OpCodes.Callvirt, mix);
            }),
            Method(type, "IndirectCalls", typeof(int), code =>
            {
                Chosen(code);
                Float32(code, 0.2f);
                Float64(code, 0.3);
                code.Emit(OpCodes.Ldftn, three);
                code.EmitCalli(OpCodes.Calli, CallingConventions.Standard, typeof(int), Pair, null);
            }),
        ];

        var run = type.DefineMethod("Run", MethodAttributes.Public | MethodAttributes.Static, typeof(int), [typeof(int)]);
        code = run.GetILGenerator();
        code.Emit(OpCodes.Ldc_I4, 17);
        foreach (var method in positions)
        {
            code.Emit(OpCodes.Ldc_I4, 31);
            code.Emit(OpCodes.Mul);
            code.Emit(OpCodes.Ldarg_0);
            code.Emit(OpCodes.Call, method);
            code.Emit(OpCodes.Add);
        }
        code.Emit(OpCodes.Ret);
        type.CreateType();
        using var stream = new MemoryStream();
        assembly.Save(stream);
        return stream.ToArray();
    }

    private static MethodBuilder Method(TypeBuilder type, string name, Type returnType, Action<ILGenerator> write)
    {
        var method = type.DefineMethod(name, MethodAttributes.Private | MethodAttributes.Static, returnType, [typeof(int)]);
        var code = method.GetILGenerator();
        write(code);
        code.Emit(OpCodes.Ret);
        return method;
    }

    // The input plus an offset, as a float64 and as a float32.
    private static void Float64(ILGenerator code, double offset)
    {
        code.Emit(OpCodes.Ldarg_0);
        code.Emit(OpCodes.Conv_R8);
        code.Emit(OpCodes.Ldc_R8, offset);
        code.Emit(OpCodes.Add);
    }

    private static void Float32(ILGenerator code, float offset)
    {
        code.Emit(OpCodes.Ldarg_0);
        code.Emit(OpCodes.Conv_R4);
        code.Emit(OpCodes.Ldc_R4, offset);
        code.Emit(OpCodes.Add);
    }

    // One of two float64s, by the input's sign.
    private static void Chosen(ILGenerator code)
    {
        var negative = code.DefineLabel();
        var chosen = code.DefineLabel();
        code.Emit(OpCodes.Ldarg_0);
        code.Emit(OpCodes.Ldc_I4_0);
        code.Emit(OpCodes.Blt, negative);
        Float64(code, 0.1);
        code.Emit(OpCodes.Br, chosen);
        code.MarkLabel(negative);
        Float64(code, 0.7);
        code.MarkLabel(chosen);
    }

    // Stores to an element of a float32 and of a float64 array, by stelem where there is no shorter form.
    private static void Elements(ILGenerator code, OpCode? narrow, OpCode? wide)
    {
        Element(typeof(float), narrow, OpCodes.Ldelem_R4, () => Float64(code, 0.1));
        Element(typeof(double), wide, OpCodes.Ldelem_R8, () => Float32(code, 0.2f));
        Digits(code);

        void Element(Type element, OpCode? store, OpCode load, Action value)
        {
            code.Emit(OpCodes.Ldc_I4_2);
            code.Emit(OpCodes.Newarr, element);
            code.Emit(OpCodes.Dup);
            code.Emit(OpCodes.Ldc_I4_1);
            value();
            if (store is { } shorter) code.Emit(shorter);
            else code.Emit(OpCodes.Stelem, element);
            code.Emit(OpCodes.Ldc_I4_1);
            code.Emit(load);
        }
    }

    // Stores through a local's address, by stobj where there is no shorter form.
    private static void Memory(ILGenerator code, OpCode? narrow, OpCode? wide)
    {
        Place(typeof(float), narrow, () => Float64(code, 0.1));
        Place(typeof(double), wide, () => Float32(code, 0.2f));
        Digits(code);

        void Place(Type type, OpCode? store, Action value)
        {
            var place = code.DeclareLocal(type);
            code.Emit(OpCodes.Ldloca, place);
            value();
            if (store is { } shorter) code.Emit(shorter);
            else code.Emit(OpCodes.Stobj, type);
            code.Emit(OpCodes.Ldloc, place);
        }
    }

    // The two numbers on the stack as an int32 that their last digits change.
    private static void Digits(ILGenerator code)
    {
        var second = code.DeclareLocal(typeof(double));
        code.Emit(OpCodes.Conv_R8);
        code.Emit(OpCodes.Stloc, second);
        LastDigits();
        code.Emit(OpCodes.Ldc_I4, 7);
        code.Emit(OpCodes.Mul);
        code.Emit(OpCodes.Ldloc, second);
        LastDigits();
        code.Emit(OpCodes.Add);

        void LastDigits()
        {
            code.Emit(OpCodes.Conv_R8);
            code.Emit(OpCodes.Ldc_R8, 1e12);
            code.Emit(OpCodes.Mul);
            code.Emit(OpCodes.Conv_I8);
            code.Emit(OpCodes.Conv_I4);
        }
    }
}
