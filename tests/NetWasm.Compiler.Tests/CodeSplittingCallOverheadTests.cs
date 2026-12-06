// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Diagnostics;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// What a call from the main module into a loaded piece costs (docs/code-splitting.md#call-overhead): a moved function's
// index in the main module names a stand-in, which checks the piece's slot of the split table and calls through it. The
// loop calls a method only the piece constructs a receiver for, which the closed world devirtualizes, so the unsplit
// build calls it directly and the split build calls its stand-in. Timed under Node; excluded from normal runs.
public sealed class CodeSplittingCallOverheadTests(ITestOutputHelper output)
{
    private const int MillionsOfCalls = 200;

    private const string Source = """
        using System.Runtime.CompilerServices;
        using NetWasm.Splitting;

        public abstract class Step { public abstract int Apply(int value); }

        public sealed class AddThree : Step
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            public override int Apply(int value) => (value + 3) & 0xFFFF;
        }

        public static class Steps
        {
            public static Step Make() => new AddThree();
        }

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                var step = LazyModule.LoadAsync("steps", () => Steps.Make()).GetAwaiter().GetResult();
                var total = 0;
                for (var i = 0; i < input * 1_000_000; i++) total = step.Apply(total);
                return total & 0x7F;
            }
        }
        """;

    [Fact]
    [Trait("Category", "Performance")]
    public void ACallIntoALoadedPieceCostsLittleMoreThanADirectCall()
    {
        using var assets = TestAssets.Create();
        var whole = CodeSplittingCompilationTests.Compile(assets, "OverheadWhole", Source, split: false,
            optimization: FinalWasmOptimization.O2);
        var split = CodeSplittingCompilationTests.Compile(assets, "OverheadSplit", Source, split: true,
            optimization: FinalWasmOptimization.O2);
        Assert.Equal("steps", Assert.Single(split.Pieces).Name);
        Assert.Contains(split.Pieces[0].Methods, method => method.Contains("AddThree::Apply", StringComparison.Ordinal));
        var expected = (int)((3L * MillionsOfCalls * 1_000_000) % 65536) & 0x7F;

        var wholeTime = Time(() => CompilerTestSupport.ExecuteWithStandardWasiNode(
            whole.ApplicationModule, assets.Directory, MillionsOfCalls, WasmTarget.Wasm32, whole.StaticDataEnd), expected)
            - Time(() => CompilerTestSupport.ExecuteWithStandardWasiNode(
            whole.ApplicationModule, assets.Directory, 0, WasmTarget.Wasm32, whole.StaticDataEnd), 0);
        var splitTime = Time(() => CompilerTestSupport.ExecuteSplitWithStandardWasiNode(
            split.ApplicationModule, [split.Pieces[0].Module], assets.Directory, MillionsOfCalls, WasmTarget.Wasm32,
            split.StaticDataEnd), expected)
            - Time(() => CompilerTestSupport.ExecuteSplitWithStandardWasiNode(
            split.ApplicationModule, [split.Pieces[0].Module], assets.Directory, 0, WasmTarget.Wasm32,
            split.StaticDataEnd), 0);
        var calls = MillionsOfCalls * 1_000_000.0;
        output.WriteLine($"direct: {wholeTime.TotalNanoseconds / calls:F2} ns per call ({wholeTime.TotalMilliseconds:F0} ms)");
        output.WriteLine($"through a stand-in: {splitTime.TotalNanoseconds / calls:F2} ns per call " +
            $"({splitTime.TotalMilliseconds:F0} ms)");
        // A loose bound: the stand-in adds a table read, a null check and an indirect call.
        Assert.InRange(splitTime.TotalNanoseconds / calls, 0, Math.Max(5, 4 * wholeTime.TotalNanoseconds / calls));
    }

    // The fastest of three runs, each checked.
    private static TimeSpan Time(Func<int> run, int expected)
    {
        var best = TimeSpan.MaxValue;
        for (var attempt = 0; attempt < 3; attempt++)
        {
            var watch = Stopwatch.StartNew();
            Assert.Equal(expected, run());
            if (watch.Elapsed < best) best = watch.Elapsed;
        }
        return best;
    }
}
