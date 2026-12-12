// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// The closure builds after the first replay its receiver-flow admissions. Run calls SetLimit on a Savings with 2060 and
// on a Basic, which keeps Account's SetLimit, with 2029: the first build admits each call its own receiver, and the
// constant-argument reduction specializes each override for the one value its one call passes. A later reduction folds
// the call to Fee, whose specialized body returns a constant, and renumbers Run. Each call keeps its call-site key, so
// the next build still gives it its own receiver; given the union over SetLimit's calls in Run, the 2060 call would
// reach Account's SetLimit, specialized for 2029, and the reduction's backstop would fail the compile (NW1011).
public sealed class ReceiverFlowReplayRenumberedBodyCompilationTests
{
    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.Oz)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O1)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O1)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.Oz)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O3)]
    public void EachCallKeepsItsReceiverAfterAReductionRenumbersItsBody(WasmTarget target, FinalWasmOptimization preset)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("RenumberedBodyReplay", Source);
        var result = NetWasmCompiler.Compile(new(assembly, [assets.CoreLib], "RenumberedBodyReplay.EntryPoint", "Start",
            [new("run", "RenumberedBodyReplay.EntryPoint", "Start")], Target: target, Optimization: preset,
            WitPath: Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0"),
            WitWorld: "netwasm:platform/platform@1.0.0"));
        CompilerTestSupport.ValidateWithNode(result.ApplicationModule, assets.Directory);
        Assert.Equal(42, CompilerTestSupport.ExecuteWithStandardWasiNode(result.ApplicationModule,
            assets.Directory, 41, target, result.StaticDataEnd));
    }

    private const string Source = """
        using System.Runtime.CompilerServices;
        namespace RenumberedBodyReplay;

        abstract class Account
        {
            public int Limit;
            public virtual void SetLimit(int value) => Limit = value;
        }

        sealed class Savings : Account
        {
            public override void SetLimit(int value) => Limit = value + 1;
        }

        sealed class Basic : Account
        {
        }

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            static int Fee(int months) => months * 3;

            // Only the flow knows what each returns: the calls in Run stay dispatched.
            [MethodImpl(MethodImplOptions.NoInlining)]
            static Account OpenSavings() => new Savings();

            [MethodImpl(MethodImplOptions.NoInlining)]
            static Account OpenBasic() => new Basic();

            public static int Start(int input) => input == 41 ? Run(41) : -1;

            [MethodImpl(MethodImplOptions.NoInlining)]
            static int Run(int input)
            {
                var savings = OpenSavings();
                var basic = OpenBasic();
                savings.SetLimit(2060);
                basic.SetLimit(2029);
                var fee = Fee(4);
                return savings.Limit - 2061 + basic.Limit - 2029 + fee - 12 + input + 1;
            }
        }
        """;
}
