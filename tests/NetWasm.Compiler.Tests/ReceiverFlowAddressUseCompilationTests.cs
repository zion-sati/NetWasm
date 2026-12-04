// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Text.Json;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests;

// A local's address that is only compared, branched on, or turned into an integer and compared is not written
// through: the local keeps its receivers, and the virtual call on it reports no bound. Any of these uses escaping the
// address gives the local a top ("address escapes"). C# does not write these shapes for a reference-typed local;
// CoreLib's rewritten bodies (an inlined Unsafe.IsNullRef) and IL-written code do.
public sealed class ReceiverFlowAddressUseCompilationTests
{
    [Theory]
    [InlineData("Compare")]
    [InlineData("Branch")]
    [InlineData("Conversion")]
    public void AnAddressThatIsOnlyComparedDoesNotEscape(string use)
    {
        using var assets = TestAssets.Create();
        var assembly = Path.Combine(assets.Directory, "AddressUse.dll");
        File.WriteAllBytes(assembly, AddressUseAssembly(use));
        var trace = Path.Combine(assets.Directory, "address-use.jsonl");

        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], WasmTarget.Wasm32,
            ReferenceAssemblyAliases: ImmutableDictionary<string, string>.Empty.Add("System.Private.CoreLib", "NetWasm.CoreLib"),
            DiagnosticTracePath: trace, ProjectDirectory: assets.Directory, Optimization: FinalWasmOptimization.O1)
        {
            ReceiverFlowAudit = true,
        });

        Assert.Equal(4, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 1, WasmTarget.Wasm32,
            result.StaticDataEnd));
        using var report = JsonDocument.Parse(File.ReadAllText(trace + ".passes/03-receiver-flow.json"));
        var bounds = report.RootElement.GetProperty("boundedSites").EnumerateArray()
            .Where(static site => site.GetProperty("site").GetString()!.Contains("EntryPoint", System.StringComparison.Ordinal))
            .SelectMany(static site => site.GetProperty("bounds").EnumerateArray().Select(static bound => bound.GetString()))
            .ToArray();
        Assert.Empty(bounds);
    }

    // Run(input): Keep = new Circle(); local = new Square(); the address use; local.Area(). Circle is allocated, so a
    // local that lost its receivers would dispatch to both.
    private static byte[] AddressUseAssembly(string use)
    {
        var builder = new PersistedAssemblyBuilder(new AssemblyName("AddressUse"), typeof(object).Assembly);
        var module = builder.DefineDynamicModule("AddressUse.dll");
        var shape = module.DefineType("Shape", TypeAttributes.Public | TypeAttributes.Abstract);
        var shapeConstructor = shape.DefineDefaultConstructor(MethodAttributes.Family);
        var area = shape.DefineMethod("Area", MethodAttributes.Public | MethodAttributes.Virtual | MethodAttributes.Abstract |
            MethodAttributes.NewSlot | MethodAttributes.HideBySig, typeof(int), Type.EmptyTypes);
        TypeBuilder Derived(string name, int value, out ConstructorBuilder constructor)
        {
            var type = module.DefineType(name, TypeAttributes.Public | TypeAttributes.Sealed, shape);
            constructor = type.DefineConstructor(MethodAttributes.Public, CallingConventions.Standard, Type.EmptyTypes);
            var il = constructor.GetILGenerator();
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Call, shapeConstructor);
            il.Emit(OpCodes.Ret);
            var method = type.DefineMethod("Area", MethodAttributes.Public | MethodAttributes.Virtual | MethodAttributes.HideBySig,
                typeof(int), Type.EmptyTypes);
            il = method.GetILGenerator();
            il.Emit(OpCodes.Ldc_I4, value);
            il.Emit(OpCodes.Ret);
            type.DefineMethodOverride(method, area);
            return type;
        }
        var square = Derived("Square", 4, out var squareConstructor);
        var circle = Derived("Circle", 9, out var circleConstructor);
        var entry = module.DefineType("EntryPoint", TypeAttributes.Public | TypeAttributes.Abstract | TypeAttributes.Sealed);
        var keep = entry.DefineField("Keep", shape, FieldAttributes.Public | FieldAttributes.Static);
        var run = entry.DefineMethod("Run", MethodAttributes.Public | MethodAttributes.Static, typeof(int), [typeof(int)]);
        var code = run.GetILGenerator();
        var local = code.DeclareLocal(shape);
        code.Emit(OpCodes.Newobj, circleConstructor);
        code.Emit(OpCodes.Stsfld, keep);
        code.Emit(OpCodes.Newobj, squareConstructor);
        code.Emit(OpCodes.Stloc, local);
        switch (use)
        {
            case "Compare":
                code.Emit(OpCodes.Ldloca, local);
                code.Emit(OpCodes.Ldc_I4_0);
                code.Emit(OpCodes.Conv_U);
                code.Emit(OpCodes.Ceq);
                code.Emit(OpCodes.Pop);
                break;
            case "Branch":
                var next = code.DefineLabel();
                code.Emit(OpCodes.Ldloca, local);
                code.Emit(OpCodes.Brfalse, next);
                code.MarkLabel(next);
                break;
            case "Conversion":
                code.Emit(OpCodes.Ldloca, local);
                code.Emit(OpCodes.Conv_U);
                code.Emit(OpCodes.Ldc_I4_0);
                code.Emit(OpCodes.Conv_U);
                code.Emit(OpCodes.Cgt_Un);
                code.Emit(OpCodes.Pop);
                break;
        }
        code.Emit(OpCodes.Ldloc, local);
        code.Emit(OpCodes.Callvirt, area);
        code.Emit(OpCodes.Ret);
        shape.CreateType();
        square.CreateType();
        circle.CreateType();
        entry.CreateType();
        using var stream = new MemoryStream();
        builder.Save(stream);
        return stream.ToArray();
    }
}
