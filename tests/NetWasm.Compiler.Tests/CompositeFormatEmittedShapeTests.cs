// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection;
using System.Reflection.Emit;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// The constant composite format rewrite takes a params array's elements only as C# builds the array: `dup; ldc.i4 i;
// value; stelem.ref` for each element in order. IL that builds it otherwise (another store, an index it computes, an
// element out of place, an element stored on either of two paths) keeps string.Format, its parser included.
public sealed class CompositeFormatEmittedShapeTests
{
    // A method that only passes its arguments to string.Format and returns the result forwards the format: a call to it
    // with a constant format formats as desktop does.
    [Fact]
    public void AFormatForwarderFormatsAsDesktopDoes()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("FormatForwarder", """
            using System.Runtime.CompilerServices;

            public static class EntryPoint
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static string Format(string format, object argument) => string.Format(format, argument);

                public static int Run(int input) => Format("[{0:X4}]", input).Length * 100 + Format("{0}", input).Length;
            }
            """);
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: WasmTarget.Wasm32, Optimization: FinalWasmOptimization.Oz));

        Assert.Equal($"[{1234:X4}]".Length * 100 + $"{1234}".Length, CompilerTestSupport.ExecuteWithStandardWasiNode(
            result.ApplicationModule, assets.Directory, 1234, WasmTarget.Wasm32, result.StaticDataEnd));
    }

    // A method that passes its object[] to the string.Format taking one object formats the array, not its elements: it
    // loads its arguments as a forwarder does but calls an overload of another shape, so it is no forwarder, and a call
    // to it formats as desktop does.
    [Fact]
    public void AnArrayPassedAsOneArgumentIsNoForwarder()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("FormatArrayAsOne", """
            using System.Runtime.CompilerServices;

            public static class EntryPoint
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static string AsOne(string format, object[] arguments) => string.Format(format, (object)arguments);

                // The array formats as itself (its ToString), not as its first element.
                public static int Run(int input)
                {
                    var arguments = new object[] { input, 2 };
                    return AsOne("{0}", arguments) == arguments.ToString() ? 1 : 0;
                }
            }
            """);
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: WasmTarget.Wasm32, Optimization: FinalWasmOptimization.Oz));

        Assert.Equal(1, CompilerTestSupport.ExecuteWithStandardWasiNode(
            result.ApplicationModule, assets.Directory, 7, WasmTarget.Wasm32, result.StaticDataEnd));
    }

    // A method whose body loads its arguments and calls string.Format, then throws the string rather than returning it,
    // is no forwarder: a call to it stays a call (the run below never takes it).
    [Fact]
    public void AFormatCallerThatThrowsTheStringIsNoForwarder()
    {
        using var assets = TestAssets.Create();
        var assembly = new PersistedAssemblyBuilder(new AssemblyName("FormatThrower"), typeof(object).Assembly);
        var module = assembly.DefineDynamicModule("FormatThrower.dll");
        var entry = module.DefineType("FormatThrower.EntryPoint", TypeAttributes.Public);
        var thrower = entry.DefineMethod("Thrower", MethodAttributes.Public | MethodAttributes.Static, typeof(string),
            [typeof(string), typeof(object)]);
        var body = thrower.GetILGenerator();
        body.Emit(OpCodes.Ldarg_0);
        body.Emit(OpCodes.Ldarg_1);
        body.Emit(OpCodes.Call, typeof(string).GetMethod(nameof(string.Format), [typeof(string), typeof(object)])!);
        body.Emit(OpCodes.Throw);
        var run = entry.DefineMethod("Run", MethodAttributes.Public | MethodAttributes.Static, typeof(int), [typeof(int)]);
        var code = run.GetILGenerator();
        var never = code.DefineLabel();
        code.Emit(OpCodes.Ldarg_0);
        code.Emit(OpCodes.Ldc_I4, 100);
        code.Emit(OpCodes.Bgt, never);
        code.Emit(OpCodes.Ldc_I4_7);
        code.Emit(OpCodes.Ret);
        code.MarkLabel(never);
        code.Emit(OpCodes.Ldstr, "{0:N2}");
        code.Emit(OpCodes.Ldarg_0);
        code.Emit(OpCodes.Box, typeof(int));
        code.Emit(OpCodes.Call, thrower);
        code.Emit(OpCodes.Callvirt, typeof(string).GetProperty(nameof(string.Length))!.GetMethod!);
        code.Emit(OpCodes.Ret);
        entry.CreateType();
        var path = Path.Combine(assets.Directory, "FormatThrower.dll");
        assembly.Save(path);

        var result = NetWasmCompiler.Compile(new(path, [assets.CoreLib], "FormatThrower.EntryPoint", "Run", [],
            Target: WasmTarget.Wasm32,
            ReferenceAssemblyAliases: ImmutableDictionary<string, string>.Empty.Add("System.Private.CoreLib", "NetWasm.CoreLib"),
            WitPath: Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0"),
            WitWorld: "netwasm:platform/platform@1.0.0"));

        Assert.Contains(result.Program.Methods.Values, static body => body.Method.Definition.Name == "Thrower");
    }

    [Theory]
    [InlineData("a typed store")]
    [InlineData("a computed index")]
    [InlineData("an index out of place")]
    [InlineData("an element stored on two paths")]
    public void AnArrayBuiltOtherwiseKeepsStringFormat(string shape)
    {
        using var assets = TestAssets.Create();
        var assembly = new PersistedAssemblyBuilder(new AssemblyName("FormatArrayShape"), typeof(object).Assembly);
        var module = assembly.DefineDynamicModule("FormatArrayShape.dll");
        var entry = module.DefineType("FormatArrayShape.EntryPoint", TypeAttributes.Public);
        var method = entry.DefineMethod("Run", MethodAttributes.Public | MethodAttributes.Static, typeof(int), [typeof(int)]);
        var code = method.GetILGenerator();
        code.Emit(OpCodes.Ldstr, "{0:N2}|{1}");
        code.Emit(OpCodes.Ldc_I4_2);
        code.Emit(OpCodes.Newarr, typeof(object));
        for (var element = 0; element < 2; element++)
        {
            code.Emit(OpCodes.Dup);
            if (shape == "an element stored on two paths" && element == 0)
            {
                // Either path stores the element, so the copy dup made has two stores besides the next dup.
                var other = code.DefineLabel();
                var join = code.DefineLabel();
                code.Emit(OpCodes.Ldarg_0);
                code.Emit(OpCodes.Brtrue, other);
                code.Emit(OpCodes.Ldc_I4_0);
                code.Emit(OpCodes.Ldarg_0);
                code.Emit(OpCodes.Box, typeof(int));
                code.Emit(OpCodes.Stelem_Ref);
                code.Emit(OpCodes.Br, join);
                code.MarkLabel(other);
                code.Emit(OpCodes.Ldc_I4_0);
                code.Emit(OpCodes.Ldarg_0);
                code.Emit(OpCodes.Box, typeof(int));
                code.Emit(OpCodes.Stelem_Ref);
                code.MarkLabel(join);
                continue;
            }
            if (shape == "a computed index" && element == 0)
            {
                code.Emit(OpCodes.Ldc_I4_0);
                code.Emit(OpCodes.Ldc_I4_0);
                code.Emit(OpCodes.Add);
            }
            else
            {
                code.Emit(OpCodes.Ldc_I4, shape == "an index out of place" ? 1 - element : element);
            }
            code.Emit(OpCodes.Ldarg_0);
            code.Emit(OpCodes.Box, typeof(int));
            if (shape == "a typed store" && element == 1)
            {
                code.Emit(OpCodes.Stelem, typeof(object));
            }
            else
            {
                code.Emit(OpCodes.Stelem_Ref);
            }
        }
        code.Emit(OpCodes.Call, typeof(string).GetMethod(nameof(string.Format), [typeof(string), typeof(object[])])!);
        code.Emit(OpCodes.Callvirt, typeof(string).GetProperty(nameof(string.Length))!.GetMethod!);
        code.Emit(OpCodes.Ret);
        entry.CreateType();
        var path = Path.Combine(assets.Directory, "FormatArrayShape.dll");
        assembly.Save(path);

        var result = NetWasmCompiler.Compile(new(path, [assets.CoreLib], "FormatArrayShape.EntryPoint", "Run", [],
            Target: WasmTarget.Wasm32,
            ReferenceAssemblyAliases: ImmutableDictionary<string, string>.Empty.Add("System.Private.CoreLib", "NetWasm.CoreLib"),
            WitPath: Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0"),
            WitWorld: "netwasm:platform/platform@1.0.0"));

        Assert.Contains(result.Program.Methods.Values.Concat(result.Program.ConstructedMethods.Values),
            static body => $"{body.Method.DeclaringType.FullName}::{body.Method.Definition.Name}" == "System.Text.ValueStringBuilder::AppendFormatHelper");
    }
}
