// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Diagnostics;

namespace NetWasm.Compiler.Cli.Tests;

public sealed class NwcTimingsObserverTests
{
    [Fact]
    public void RequiresAConsole() =>
        Assert.Throws<ArgumentNullException>(() => new NwcTimingsObserver(null!));

    // Every stage the compile can report has its own name in the line, in the order the stages ran.
    [Fact]
    public void NamesEveryStage()
    {
        var stages = Enum.GetValues<CompilerMetricStage>();

        var line = NwcTimingsObserver.Format(Report(CompilerMetricsOutcome.Succeeded,
            [.. stages.Select(static stage => Stage(stage, 1))]));

        Assert.Equal(
            "nwc timings: initialization 1 ms, metadata 1 ms, preparation 1 ms, analysis 1 ms, layouts 1 ms, root maps 1 ms, "
            + "emission 1 ms, complexity 1 ms, validation 1 ms, interop manifest 1 ms, results 1 ms, failure report 1 ms, "
            + "early cutoff 1 ms; total 13 ms",
            line);
    }

    // A stage that runs more than once (one per round) shows once, with its time summed.
    [Fact]
    public void SumsAStageThatRanMoreThanOnce() =>
        Assert.Equal("nwc timings: analysis 30 ms; total 30 ms", NwcTimingsObserver.Format(Report(
            CompilerMetricsOutcome.Succeeded, [Stage(CompilerMetricStage.Analysis, 10), Stage(CompilerMetricStage.Analysis, 20)])));

    // A compile that did not succeed says how it ended, so its times are not read as a whole compile's.
    [Theory]
    [InlineData(CompilerMetricsOutcome.Failed, "failed")]
    [InlineData(CompilerMetricsOutcome.Canceled, "canceled")]
    public void SaysHowACompileThatDidNotSucceedEnded(CompilerMetricsOutcome outcome, string ended) =>
        Assert.Equal($"nwc timings: metadata 5 ms; total 5 ms ({ended})",
            NwcTimingsObserver.Format(Report(outcome, [Stage(CompilerMetricStage.Metadata, 5)])));

    [Fact]
    public void AStageWithoutANameFailsLoudly() =>
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            NwcTimingsObserver.Format(Report(CompilerMetricsOutcome.Succeeded, [Stage((CompilerMetricStage)int.MaxValue, 1)])));

    [Fact]
    public void RequiresAReport()
    {
        Assert.Throws<ArgumentNullException>(() => NwcTimingsObserver.Format(null!));
        Assert.Throws<ArgumentNullException>(() => new NwcTimingsObserver(new CompileCliCommandTests.LinesConsole()).Report(null!));
    }

    private static CompilerMetricsReport Report(CompilerMetricsOutcome outcome, ImmutableArray<CompilerStageMetrics> stages) =>
        new(outcome, null, TimeSpan.FromMilliseconds(stages.Sum(static stage => stage.Duration.TotalMilliseconds)),
            TimeSpan.Zero, TimeSpan.Zero, stages);

    private static CompilerStageMetrics Stage(CompilerMetricStage stage, int milliseconds) =>
        new(stage, TimeSpan.FromMilliseconds(milliseconds), ImmutableDictionary<string, long>.Empty);
}
