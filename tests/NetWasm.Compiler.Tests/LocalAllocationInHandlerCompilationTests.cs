// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection;
using System.Reflection.Emit;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// ECMA-335 III.3.47: no localloc in a filter, catch, finally or fault. C# has no way to write one, so the methods are IL.
public sealed class LocalAllocationInHandlerCompilationTests
{
    [Theory]
    [InlineData("filter")]
    [InlineData("catch")]
    [InlineData("finally")]
    [InlineData("fault")]
    public void AMethodTheProgramReachesIsRejectedAtTheAllocation(string region)
    {
        using var assets = TestAssets.Create();
        var allocation = Write(assets, region, "Allocate");

        var exception = Assert.Throws<CompilerException>(() => Compile(assets));

        Assert.Equal(DiagnosticCode.InvalidCil, exception.Diagnostic.Code);
        Assert.Contains("localloc appears within an exception filter or handler", exception.Message);
        Assert.Contains("Allocate", exception.Diagnostic.Method);
        Assert.Equal(allocation, exception.Diagnostic.IlOffset);
    }

    [Theory]
    [InlineData("filter")]
    [InlineData("catch")]
    [InlineData("finally")]
    [InlineData("fault")]
    public void ALibraryWithSuchAMethodThatNobodyCallsCompiles(string region)
    {
        using var assets = TestAssets.Create();
        Write(assets, region, "Ordinary");

        Compile(assets);
    }

    [Fact]
    public void ATryBodyMayAllocate()
    {
        using var assets = TestAssets.Create();
        Write(assets, "try", "Allocate");

        Compile(assets);
    }

    // A library with Allocate, which has a localloc in the region, and Ordinary; the program calls one of the two. Returns
    // the localloc's offset.
    private static int Write(TestAssets assets, string region, string called)
    {
        var libraryBuilder = new PersistedAssemblyBuilder(new AssemblyName("Allocations"), typeof(object).Assembly);
        var type = Define(libraryBuilder, "Library");
        var allocate = Method(type, "Allocate");
        var allocation = EmitAllocation(allocate.GetILGenerator(), region);
        var ordinary = Method(type, "Ordinary");
        ordinary.GetILGenerator().Emit(OpCodes.Ldarg_0);
        ordinary.GetILGenerator().Emit(OpCodes.Ret);
        type.CreateType();
        libraryBuilder.Save(Path.Combine(assets.Directory, "Allocations.dll"));

        var programBuilder = new PersistedAssemblyBuilder(new AssemblyName("Program"), typeof(object).Assembly);
        var entry = Define(programBuilder, "EntryPoint");
        var code = Method(entry, "Run").GetILGenerator();
        code.Emit(OpCodes.Ldarg_0);
        code.Emit(OpCodes.Call, called == "Allocate" ? allocate : ordinary);
        code.Emit(OpCodes.Ret);
        entry.CreateType();
        programBuilder.Save(Path.Combine(assets.Directory, "Program.dll"));
        return allocation;
    }

    private static void Compile(TestAssets assets) => NetWasmCompiler.Compile(new CompilerOptions(
        Path.Combine(assets.Directory, "Program.dll"), [assets.CoreLib, Path.Combine(assets.Directory, "Allocations.dll")],
        "EntryPoint", "Run", [],
        ReferenceAssemblyAliases: ImmutableDictionary<string, string>.Empty.Add("System.Private.CoreLib", "NetWasm.CoreLib"),
        ProjectDirectory: assets.Directory));

    private static TypeBuilder Define(PersistedAssemblyBuilder assembly, string name) =>
        assembly.DefineDynamicModule(name).DefineType(name, TypeAttributes.Public | TypeAttributes.Abstract | TypeAttributes.Sealed);

    private static MethodBuilder Method(TypeBuilder type, string name) =>
        type.DefineMethod(name, MethodAttributes.Public | MethodAttributes.Static, typeof(int), [typeof(int)]);

    private static int EmitAllocation(ILGenerator code, string region)
    {
        var allocation = 0;
        void Allocate(string where)
        {
            if (where != region) return;
            code.Emit(OpCodes.Ldc_I4_8);
            code.Emit(OpCodes.Conv_U);
            allocation = code.ILOffset;
            code.Emit(OpCodes.Localloc);
            code.Emit(OpCodes.Pop);
        }

        code.BeginExceptionBlock();
        code.Emit(OpCodes.Nop);
        Allocate("try");
        if (region == "filter")
        {
            code.BeginExceptFilterBlock();
            code.Emit(OpCodes.Pop);
            Allocate("filter");
            code.Emit(OpCodes.Ldc_I4_1);
            code.BeginCatchBlock(null!);
            code.Emit(OpCodes.Pop);
        }
        else if (region == "finally")
        {
            code.BeginFinallyBlock();
            Allocate("finally");
        }
        else if (region == "fault")
        {
            code.BeginFaultBlock();
            Allocate("fault");
        }
        else
        {
            code.BeginCatchBlock(typeof(Exception));
            code.Emit(OpCodes.Pop);
            Allocate("catch");
        }
        code.EndExceptionBlock();
        code.Emit(OpCodes.Ldarg_0);
        code.Emit(OpCodes.Ret);
        return allocation;
    }
}
