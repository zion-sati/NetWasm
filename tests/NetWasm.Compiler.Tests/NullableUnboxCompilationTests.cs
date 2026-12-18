// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Tests.Correctness;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// The unboxes NullableUnboxCorpusTests runs against desktop. The optimizing levels build an unboxed Nullable<T> field by
// field (unbox.any T, after castclass T where unbox.any T also takes an enum for its primitive) only where its local then
// splits, so it needs no value frame; any other keeps its unbox.any Nullable<T>. A struct unboxed into a local that
// splits is read field by field out of its box (unbox T). No plain unbox of a primitive, an enum or a vector needs a
// frame at any level.
public sealed partial class NullableUnboxCompilationTests
{
    // Values that go only to a return or a call's argument, which the struct conventions carry in lanes, so their locals
    // split at every optimizing level. UnboxPairBelow's Pair argument keeps it a frame of its own.
    private static readonly string[] PassedOn = ["UnboxBelow", "UnboxArgument", "UnboxGenericArgument", "UnboxReturned"];

    // Values read through Nullable's accessors, whose locals split once the accessors inline (O3 and Oz).
    private static readonly string[] ReadInPlace =
    [
        "UnboxInt", "UnboxEnum", "UnboxLong", "UnboxCoalesce", "UnboxVector", "UnboxTwoSites", "UnboxLoop", "UnboxCaught",
        "UnboxPair", "UnboxNamed",
    ];

    // Of those, the ones whose unbox.any T takes only a boxed T, which need no castclass.
    private static readonly string[] Exact = ["UnboxVector", "UnboxPair", "UnboxNamed"];

    private static readonly string[] Plain = ["UnboxPlainInt", "UnboxPlainEnum", "UnboxPlainDouble", "UnboxPlainVector", "UnboxPlainPair"];

    // Structs unboxed into a local, which splits at every optimizing level.
    private static readonly string[] PlainLocals = ["UnboxPlainLocal", "UnboxPlainNamed", "UnboxPlainUnread"];

    // Values a box, a field, an array element, a virtual call or an escaping address takes whole, which keep their
    // unbox at every level, as does a struct of more fields than a split takes (UnboxWide).
    private static readonly string[] Whole = ["UnboxBoxed", "UnboxField", "UnboxElement", "UnboxVirtual", "UnboxEscaped", "UnboxWide"];

    [Theory]
    [InlineData(FinalWasmOptimization.O0, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O1, WasmTarget.Wasm64)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm64)]
    [InlineData(FinalWasmOptimization.Oz, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.Oz, WasmTarget.Wasm64)]
    public void UnboxesAreBuiltFieldByFieldOnlyWhereTheirLocalsSplit(FinalWasmOptimization optimization, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var path = assets.CompileOptimizedSource($"NullableUnboxFrames_{optimization}_{target}", NullableUnboxCorpusTests.Source);
        var result = NetWasmCompiler.Compile(new(path, [assets.CoreLib], "NullableUnboxFixture.EntryPoint", "All", [],
            Target: target, Optimization: optimization));
        var optimizes = optimization != FinalWasmOptimization.O0;
        var inlines = optimization is FinalWasmOptimization.O3 or FinalWasmOptimization.Oz;
        string[] passed = [.. PassedOn, "UnboxPairBelow"];
        string[] expanded = [.. optimizes ? passed : [], .. inlines ? ReadInPlace : []];
        string[] kept = [.. Whole, .. optimizes ? [] : passed, .. inlines ? [] : ReadInPlace];

        foreach (var name in expanded)
        {
            var unboxes = Unboxes(result, name);
            Assert.True(unboxes.Nullable == 0 && unboxes.Values > 0, $"{name}: {unboxes}");
            Assert.True(Exact.Contains(name) ? unboxes.Casts == 0 : unboxes.Casts == unboxes.Values, $"{name}: {unboxes}");
        }
        Assert.All(kept, name => Assert.True(Unboxes(result, name) is { Casts: 0, Nullable: > 0 }, $"{name}: {Unboxes(result, name)}"));
        // Of its two values, the one whose address escapes keeps its unbox.
        Assert.Equal(inlines ? 1 : 2, Unboxes(result, "UnboxMixed").Nullable);
        Assert.All(PlainLocals, name => Assert.Equal(optimizes ? (0, 1) : (1, 0), StructUnboxes(result, name)));

        var functions = Functions(assets, result);
        string[] split = [.. PlainLocals, .. PassedOn];
        string[] frameless = [.. Plain, .. optimizes ? split : [], .. inlines ? ReadInPlace : []];
        foreach (var name in frameless)
        {
            var bodies = functions[$"$NullableUnboxFixture.EntryPoint::{name}"].ToArray();
            Assert.True(bodies.Length > 0, name);
            Assert.All(bodies, body => Assert.False(FramePattern().IsMatch(body), name));
        }
    }

    // The method's optimized body: its castclass instructions, its unbox.any of a Nullable<T>, and its reads of a T out
    // of a box (unbox.any T, or unbox T where a struct T's local splits).
    private static (int Casts, int Nullable, int Values) Unboxes(CompilationResult result, string name)
    {
        var body = Body(result, name);
        var nullable = new NullableTypeResolver();
        int Count(Func<CliTypeIdentity, bool> unboxes) => body.Instructions.Count(instruction => instruction is
        { Operation: CilOperation.UnboxAny or CilOperation.Unbox, Operand: CilOperand.TypeIdentity { Value: var type } } &&
            unboxes(type));
        return (body.Instructions.Count(static instruction => instruction.Operation == CilOperation.CastClass),
            Count(type => nullable.Resolve(type) is not null), Count(type => nullable.Resolve(type) is null));
    }

    // The method's unbox.any and unbox instructions.
    private static (int UnboxAny, int Unbox) StructUnboxes(CompilationResult result, string name)
    {
        var body = Body(result, name);
        return (body.Instructions.Count(static instruction => instruction.Operation == CilOperation.UnboxAny),
            body.Instructions.Count(static instruction => instruction.Operation == CilOperation.Unbox));
    }

    private static CilMethodBody Body(CompilationResult result, string name) => Assert.Single(result.Program.Methods.Values,
        method => method.Method.Definition.LoopTwinOf is null && method.Method.Definition.Name == name).Body;

    private static ILookup<string, string> Functions(TestAssets assets, CompilationResult result)
    {
        var module = Path.Combine(assets.Directory, "application.wasm");
        File.WriteAllBytes(module, result.ApplicationModule);
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        var printed = services.GetRequiredService<IWasmTools>().Run("print", module);
        Assert.True(printed.ExitCode == 0, printed.StandardError);
        return FunctionPattern().Split(printed.StandardOutput)
            .Select(static function => (Name: function[..function.IndexOf(' ', StringComparison.Ordinal)], Body: function))
            .ToLookup(static function => function.Name, static function => function.Body);
    }

    [GeneratedRegex(@"\n\s*\(func ")]
    private static partial Regex FunctionPattern();

    [GeneratedRegex(@"call \$\S*value_frame_enter")]
    private static partial Regex FramePattern();
}
