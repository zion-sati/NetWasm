// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.RegularExpressions;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Correctness;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests;

// What LoopLeftInSeveralWaysCorpusTests runs has no dispatcher for its loops, which each step of a loop would go through.
// The loop over the async stream has one: the code after its protected block goes back into it.
public sealed class LoopLeftInSeveralWaysCompilationTests
{
    [Theory]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void ALoopLeftInSeveralWaysHasLabelsBesideProtectedBlocks(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("Fixture", LoopLeftInSeveralWaysCorpusTests.Source);
        var trace = Path.Combine(assets.Directory, "trace.txt");

        NetWasmCompiler.Compile(CreateReactorOptions(
            assets, assembly, "NetWasm.Correctness.LoopLeftInSeveralWays.EntryPoint", "Run", WasmTarget.Wasm32) with
        {
            Optimization = optimization,
            DiagnosticTracePath = trace,
        });

        var methods = Regex.Split(File.ReadAllText(trace), @"^\[method NetWasm\.Correctness\.LoopLeftInSeveralWays\.", RegexOptions.Multiline)[1..];
        Assert.NotEmpty(methods);
        var dispatched = methods.Select(static method => method.Split("\n[method ")[0])
            .Where(static method => method.Contains("dispatcher entry=", StringComparison.Ordinal))
            .Select(static method => method[..method.IndexOf(']', StringComparison.Ordinal)]);
        Assert.Equal("EntryPoint::AwaitedStream", string.Join(", ", dispatched));
    }
}
