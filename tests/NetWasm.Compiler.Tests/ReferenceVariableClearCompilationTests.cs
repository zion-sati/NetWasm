// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Correctness;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// List<string>'s enumerator, split into locals once inlined, clears its _current with initobj through the local's
// address, and a generic out parameter, inlined, clears its variable with initobj and assigns it with stobj: the clear
// becomes the local's store of null and the assignment its store, so no loop keeps its reference local in a value frame,
// nor does the async method whose loop does the same before an await. Kept through the address, each local lived in a
// mapped value frame entered for every call. At Oz List<string>'s MoveNext is not inlined, so its enumerator stays a
// struct passed by address and keeps its frame there.
public sealed class ReferenceVariableClearCompilationTests
{
    [Theory]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void ClearedReferenceLocalsTakeNoValueFrame(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("ReferenceVariableClearShapes", ReferenceVariableClearCorpusTests.Source);
        var compilation = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "NetWasm.Correctness.ReferenceVariableClears.EntryPoint", "Run", [],
            Optimization: optimization));

        var module = Path.Combine(assets.Directory, "application.wasm");
        File.WriteAllBytes(module, compilation.ApplicationModule);
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        var printed = services.GetRequiredService<IWasmTools>().Run("print", module);
        Assert.True(printed.ExitCode == 0, printed.StandardError);
        var functions = Regex.Split(printed.StandardOutput, @"\n\s*\(func ")
            .Skip(1)
            .ToDictionary(static function => function[..function.IndexOfAny([' ', '\n'])], StringComparer.Ordinal);
        foreach (var method in optimization == FinalWasmOptimization.O3
                     ? ["SumLengths", "OutClears", "ClearedAcrossAwait"]
                     : new[] { "OutClears", "ClearedAcrossAwait" })
        {
            Assert.DoesNotContain("value_frame_enter", functions["$NetWasm.Correctness.ReferenceVariableClears.EntryPoint::" + method],
                StringComparison.Ordinal);
        }
    }
}
