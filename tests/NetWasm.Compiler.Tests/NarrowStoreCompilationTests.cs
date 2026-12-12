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

// ECMA-335 III.1.6: an int32 stored to a local or argument, passed as an argument or returned where a smaller integer
// type is declared is truncated to that type. C# converts explicitly before every such store, so only IL that relies on
// the implicit truncation shows whether the compiler narrows the value as desktop .NET does, including where a range
// analysis assumes a narrow local holds only its type's values: through every kind of call, a same-width change of
// sign and a dup whose other copy stays as it was. Each case is run on desktop for the expected result.
public sealed class NarrowStoreCompilationTests
{
    public static TheoryData<string, WasmTarget, FinalWasmOptimization> Cases()
    {
        var cases = new TheoryData<string, WasmTarget, FinalWasmOptimization>();
        foreach (var shape in Shapes.Keys)
        {
            foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
            {
                foreach (var optimization in new[] { FinalWasmOptimization.O0, FinalWasmOptimization.Oz, FinalWasmOptimization.O3 })
                    cases.Add(shape, target, optimization);
            }
        }

        return cases;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void ImplicitNarrowStoresMatchDesktop(string shape, WasmTarget target, FinalWasmOptimization optimization)
    {
        var image = Build(shape, Shapes[shape]);
        using var assets = TestAssets.Create();
        var assembly = Path.Combine(assets.Directory, "NarrowStore" + shape + ".dll");
        File.WriteAllBytes(assembly, image);
        var compilation = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], target,
            ReferenceAssemblyAliases: ImmutableDictionary<string, string>.Empty.Add("System.Private.CoreLib", "NetWasm.CoreLib"),
            ProjectDirectory: assets.Directory, Optimization: optimization));
        foreach (var input in new[] { 0, 1, 211, -300 })
        {
            Assert.Equal(Desktop(image, input), CompilerTestSupport.ExecuteWithStandardWasiNode(
                compilation.ApplicationModule, assets.Directory, input, target, compilation.StaticDataEnd));
        }
    }

    private static readonly Dictionary<string, Action<ModuleBuilder, TypeBuilder, ILGenerator>> Shapes = new()
    {
        // byte b = input + 300; return b;
        ["Byte"] = (_, _, code) => StoreAndLoad(code, typeof(byte), 300),
        ["SByte"] = (_, _, code) => StoreAndLoad(code, typeof(sbyte), 200),
        ["Bool"] = (_, _, code) => StoreAndLoad(code, typeof(bool), 256),
        ["Char"] = (_, _, code) => StoreAndLoad(code, typeof(char), 70000),
        ["Int16"] = (_, _, code) => StoreAndLoad(code, typeof(short), 40000),
        ["UInt16"] = (_, _, code) => StoreAndLoad(code, typeof(ushort), 70000),
        // byte b = (nint)input + 0x1_0000_012C; return b; (a native int, 64 bits wide on wasm64)
        ["NativeIntByte"] = (_, _, code) =>
        {
            var local = code.DeclareLocal(typeof(byte));
            code.Emit(OpCodes.Ldarg_0);
            code.Emit(OpCodes.Conv_I);
            code.Emit(OpCodes.Ldc_I8, 0x1_0000_012CL);
            code.Emit(OpCodes.Conv_I);
            code.Emit(OpCodes.Add);
            code.Emit(OpCodes.Stloc, local);
            code.Emit(OpCodes.Ldloc, local);
            code.Emit(OpCodes.Ret);
        },
        // short s = (ushort)(input + 40000); return s;
        ["SignChange"] = (_, _, code) =>
        {
            var local = code.DeclareLocal(typeof(short));
            Wide(code, 40000);
            code.Emit(OpCodes.Conv_U2);
            code.Emit(OpCodes.Stloc, local);
            code.Emit(OpCodes.Ldloc, local);
            code.Emit(OpCodes.Ret);
        },
        // byte b = input + 300; return b > 255;
        ["ByteAboveRange"] = (_, _, code) =>
        {
            var local = code.DeclareLocal(typeof(byte));
            Wide(code, 300);
            code.Emit(OpCodes.Stloc, local);
            code.Emit(OpCodes.Ldloc, local);
            code.Emit(OpCodes.Ldc_I4, 255);
            code.Emit(OpCodes.Cgt);
            code.Emit(OpCodes.Ret);
        },
        // byte b = input + 300, c = 100; return b - c < 0;
        ["ByteDifference"] = (_, _, code) =>
        {
            var left = code.DeclareLocal(typeof(byte));
            var right = code.DeclareLocal(typeof(byte));
            Wide(code, 300);
            code.Emit(OpCodes.Stloc, left);
            code.Emit(OpCodes.Ldc_I4, 100);
            code.Emit(OpCodes.Stloc, right);
            code.Emit(OpCodes.Ldloc, left);
            code.Emit(OpCodes.Ldloc, right);
            code.Emit(OpCodes.Sub);
            code.Emit(OpCodes.Ldc_I4_0);
            code.Emit(OpCodes.Clt);
            code.Emit(OpCodes.Ret);
        },
        // int wide = input + 300; byte b = wide (dup); return wide + b;
        ["DuplicateStays"] = (_, _, code) =>
        {
            var local = code.DeclareLocal(typeof(byte));
            Wide(code, 300);
            code.Emit(OpCodes.Dup);
            code.Emit(OpCodes.Stloc, local);
            code.Emit(OpCodes.Ldloc, local);
            code.Emit(OpCodes.Add);
            code.Emit(OpCodes.Ret);
        },
        // static int Narrow(byte value, int input) { value = input + 300; return value; } return Narrow(7, input);
        ["ByteArgumentStore"] = (_, type, code) =>
        {
            var narrow = Helper(type, "Narrow", typeof(int), [typeof(byte), typeof(int)], helper =>
            {
                helper.Emit(OpCodes.Ldarg_1);
                helper.Emit(OpCodes.Ldc_I4, 300);
                helper.Emit(OpCodes.Add);
                helper.Emit(OpCodes.Starg_S, (byte)0);
                helper.Emit(OpCodes.Ldarg_0);
                helper.Emit(OpCodes.Ret);
            });
            code.Emit(OpCodes.Ldc_I4_7);
            code.Emit(OpCodes.Ldarg_0);
            code.Emit(OpCodes.Call, narrow);
            code.Emit(OpCodes.Ret);
        },
        // static int Pass(char value) => value; return Pass(input + 70000);
        ["CharArgumentPassed"] = (_, type, code) =>
        {
            Wide(code, 70000);
            code.Emit(OpCodes.Call, Pass(type, typeof(char)));
            code.Emit(OpCodes.Ret);
        },
        // static byte Narrow(int value) => value (no conversion); return Narrow(input + 300);
        ["ByteReturned"] = (_, type, code) =>
        {
            var narrow = Helper(type, "Narrow", typeof(byte), [typeof(int)], helper =>
            {
                helper.Emit(OpCodes.Ldarg_0);
                helper.Emit(OpCodes.Ret);
            });
            Wide(code, 300);
            code.Emit(OpCodes.Call, narrow);
            code.Emit(OpCodes.Ret);
        },
        // return new Box().Pass(input + 300), Pass virtual.
        ["VirtualArgument"] = (module, _, code) =>
        {
            var box = module.DefineType("Box", TypeAttributes.Public | TypeAttributes.Class);
            var constructor = box.DefineDefaultConstructor(MethodAttributes.Public);
            var pass = box.DefineMethod("Pass", MethodAttributes.Public | MethodAttributes.Virtual | MethodAttributes.NewSlot,
                typeof(int), [typeof(byte)]);
            var body = pass.GetILGenerator();
            body.Emit(OpCodes.Ldarg_1);
            body.Emit(OpCodes.Ret);
            box.CreateType();
            code.Emit(OpCodes.Newobj, constructor);
            Wide(code, 300);
            code.Emit(OpCodes.Callvirt, pass);
            code.Emit(OpCodes.Ret);
        },
        // return new Holder(input + 300).Value, Holder(byte value) storing it.
        ["ConstructorArgument"] = (module, _, code) =>
        {
            var holder = module.DefineType("Holder", TypeAttributes.Public | TypeAttributes.Class);
            var value = holder.DefineField("Value", typeof(int), FieldAttributes.Public);
            var constructor = holder.DefineConstructor(MethodAttributes.Public, CallingConventions.Standard, [typeof(byte)]);
            var body = constructor.GetILGenerator();
            body.Emit(OpCodes.Ldarg_0);
            body.Emit(OpCodes.Call, typeof(object).GetConstructor(Type.EmptyTypes)!);
            body.Emit(OpCodes.Ldarg_0);
            body.Emit(OpCodes.Ldarg_1);
            body.Emit(OpCodes.Stfld, value);
            body.Emit(OpCodes.Ret);
            holder.CreateType();
            Wide(code, 300);
            code.Emit(OpCodes.Newobj, constructor);
            code.Emit(OpCodes.Ldfld, value);
            code.Emit(OpCodes.Ret);
        },
        // delegate int Narrow(byte value); return new Narrow(Pass)(input + 300);
        ["DelegateArgument"] = (module, type, code) =>
        {
            var narrow = module.DefineType("Narrow", TypeAttributes.Public | TypeAttributes.Sealed, typeof(MulticastDelegate));
            var constructor = narrow.DefineConstructor(MethodAttributes.Public | MethodAttributes.HideBySig |
                MethodAttributes.SpecialName | MethodAttributes.RTSpecialName, CallingConventions.Standard,
                [typeof(object), typeof(IntPtr)]);
            constructor.SetImplementationFlags(MethodImplAttributes.Runtime | MethodImplAttributes.Managed);
            var invoke = narrow.DefineMethod("Invoke", MethodAttributes.Public | MethodAttributes.HideBySig |
                MethodAttributes.NewSlot | MethodAttributes.Virtual, typeof(int), [typeof(byte)]);
            invoke.SetImplementationFlags(MethodImplAttributes.Runtime | MethodImplAttributes.Managed);
            narrow.CreateType();
            code.Emit(OpCodes.Ldnull);
            code.Emit(OpCodes.Ldftn, Pass(type, typeof(byte)));
            code.Emit(OpCodes.Newobj, constructor);
            Wide(code, 300);
            code.Emit(OpCodes.Callvirt, invoke);
            code.Emit(OpCodes.Ret);
        },
        // static T Id<T>(T value) => value; return Id<byte>(input + 300); (the callee's own return is proven by its type)
        ["GenericMethodArgument"] = (_, type, code) =>
        {
            var id = type.DefineMethod("Id", MethodAttributes.Public | MethodAttributes.Static);
            var parameter = id.DefineGenericParameters("T")[0];
            id.SetReturnType(parameter);
            id.SetParameters(parameter);
            var helper = id.GetILGenerator();
            helper.Emit(OpCodes.Ldarg_0);
            helper.Emit(OpCodes.Ret);
            Wide(code, 300);
            code.Emit(OpCodes.Call, id.MakeGenericMethod(typeof(byte)));
            code.Emit(OpCodes.Ret);
        },
        // static class Box<T> { static T Pass(T value) => value; } return Box<byte>.Pass(input + 300);
        ["GenericTypeArgument"] = (module, _, code) =>
        {
            var box = module.DefineType("Box", TypeAttributes.Public | TypeAttributes.Abstract | TypeAttributes.Sealed);
            var parameter = box.DefineGenericParameters("T")[0];
            var pass = box.DefineMethod("Pass", MethodAttributes.Public | MethodAttributes.Static, parameter, [parameter]);
            var helper = pass.GetILGenerator();
            helper.Emit(OpCodes.Ldarg_0);
            helper.Emit(OpCodes.Ret);
            box.CreateType();
            Wide(code, 300);
            code.Emit(OpCodes.Call, TypeBuilder.GetMethod(box.MakeGenericType(typeof(byte)), pass));
            code.Emit(OpCodes.Ret);
        },
        // return ((delegate*<byte, int>)&Pass)(input + 300);
        ["IndirectArgument"] = (_, type, code) =>
        {
            Wide(code, 300);
            code.Emit(OpCodes.Ldftn, Pass(type, typeof(byte)));
            code.EmitCalli(OpCodes.Calli, CallingConventions.Standard, typeof(int), [typeof(byte)], null);
            code.Emit(OpCodes.Ret);
        },
    };

    private static MethodBuilder Pass(TypeBuilder type, Type parameter) =>
        Helper(type, "Pass", typeof(int), [parameter], helper =>
        {
            helper.Emit(OpCodes.Ldarg_0);
            helper.Emit(OpCodes.Ret);
        });

    private static void StoreAndLoad(ILGenerator code, Type type, int offset)
    {
        var local = code.DeclareLocal(type);
        Wide(code, offset);
        code.Emit(OpCodes.Stloc, local);
        code.Emit(OpCodes.Ldloc, local);
        code.Emit(OpCodes.Ret);
    }

    private static void Wide(ILGenerator code, int offset)
    {
        code.Emit(OpCodes.Ldarg_0);
        code.Emit(OpCodes.Ldc_I4, offset);
        code.Emit(OpCodes.Add);
    }

    private static MethodBuilder Helper(TypeBuilder type, string name, Type returns, Type[] parameters, Action<ILGenerator> body)
    {
        var method = type.DefineMethod(name, MethodAttributes.Public | MethodAttributes.Static, returns, parameters);
        body(method.GetILGenerator());
        return method;
    }

    private static byte[] Build(string shape, Action<ModuleBuilder, TypeBuilder, ILGenerator> body)
    {
        var assembly = new PersistedAssemblyBuilder(new AssemblyName("NarrowStore" + shape), typeof(object).Assembly);
        var module = assembly.DefineDynamicModule("NarrowStore" + shape + ".dll");
        var type = module.DefineType("EntryPoint",
            TypeAttributes.Public | TypeAttributes.Abstract | TypeAttributes.Sealed);
        var run = type.DefineMethod("Run", MethodAttributes.Public | MethodAttributes.Static, typeof(int), [typeof(int)]);
        body(module, type, run.GetILGenerator());
        type.CreateType();
        using var stream = new MemoryStream();
        assembly.Save(stream);
        return stream.ToArray();
    }

    private static int Desktop(byte[] image, int input)
    {
        var context = new AssemblyLoadContext("NarrowStore", isCollectible: true);
        try
        {
            using var stream = new MemoryStream(image);
            var run = context.LoadFromStream(stream).GetType("EntryPoint")!.GetMethod("Run")!;
            return (int)run.Invoke(null, [input])!;
        }
        finally
        {
            context.Unload();
        }
    }
}
