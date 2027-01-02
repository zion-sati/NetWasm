// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Correctness;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// Which loads the optimizer takes as never null, on the program NeverNullFieldCorpusTests runs against desktop: a
// list's array in its loop, a chained constructor's fields and a base constructor's field are; a field a base
// constructor's virtual call reads early (directly or through a constructor it chains to), one exchanged or cleared,
// one a constructor reads first or fills from a parameter, a static a class constructor's call reads early and a field
// a finalizer reads are not, nor any instance field of a program that can make an object without its constructor.
public sealed class NeverNullFieldCompilationTests
{
    private const string Namespace = "NetWasm.Correctness.NeverNullFields.";

    // The levels that run the program's reducers.
    public static TheoryData<FinalWasmOptimization> Levels => [FinalWasmOptimization.O2, FinalWasmOptimization.O3, FinalWasmOptimization.Oz];

    [Theory]
    [MemberData(nameof(Levels))]
    public void OnlyFieldsNoLoadCanFindNullAreMarked(FinalWasmOptimization preset)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource($"NeverNullFields_{preset}", NeverNullFieldCorpusTests.Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], Namespace + "EntryPoint", "Run", [],
            Optimization: preset));

        // Bag.Sum loads _items (and the integer _count); Chained.Total loads Named.Name, _copy and _values.
        Assert.Single(Method(result, "Bag", "Sum").NonNullFields);
        Assert.Equal(3, Method(result, "Chained", "Total").NonNullFields.Count);
        foreach (var (type, name) in new[]
        {
            ("LateName", "Length"), ("Swapped", "Length"), ("Caught", "Length"), ("Cleared", "Get"),
            ("Given", "Length"), ("Eager", "Sum"), ("Peek", "Length"), ("Doomed", "TextLength"), ("RelayedName", "Length"),
        })
        {
            Assert.Empty(Method(result, type, name).NonNullFields);
        }
    }

    // A program that can make an object without its constructor may make one of any class it allocates.
    [Theory]
    [MemberData(nameof(Levels))]
    public void AProgramMakingUninitializedObjectsMarksNoInstanceField(FinalWasmOptimization preset)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource($"NeverNullUninitialized_{preset}", NeverNullFieldCorpusTests.UninitializedSource);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], Namespace + "EntryPoint", "Run", [],
            Optimization: preset));

        Assert.Empty(Method(result, "Made", "Length").NonNullFields);
    }

    // A generic type's class constructor sets its own instantiation's static, which needs no null check then, or another's.
    [Theory]
    [MemberData(nameof(Levels))]
    public void OnlyAnInstantiationThatSetsItsOwnStaticIsMarked(FinalWasmOptimization preset)
    {
        const string Statics = "NetWasm.Correctness.ForeignStatics.";
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource($"ForeignStatics_{preset}", ForeignInstantiationStaticsCorpusTests.Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], Statics + "EntryPoint", "Run", [],
            Optimization: preset));

        Assert.Single(Method(result, "EntryPoint", "OwnLength", Statics).NonNullFields);
        foreach (var name in new[] { "Length", "Read", "Write", "Fill", "Text", "Rows" })
        {
            Assert.Empty(Method(result, "EntryPoint", name, Statics).NonNullFields);
        }
    }

    private static CilMethodBody Method(CompilationResult result, string type, string name, string within = Namespace) =>
        Assert.Single(result.Program.Methods.Values, method => method.Method.Definition.LoopTwinOf is null &&
            method.Method.DeclaringType.FullName == within + type && method.Method.Definition.Name == name).Body;
}
