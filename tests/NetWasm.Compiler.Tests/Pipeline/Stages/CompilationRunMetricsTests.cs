// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Diagnostics;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.Stages;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

namespace NetWasm.Compiler.Tests.Pipeline.Stages;

// A run's stage is kept for its failure's report whether or not the run is measured.
public sealed class CompilationRunMetricsTests
{
    private readonly List<object?[]> _started = [];
    private readonly List<object?[]> _counted = [];

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AStartedStageIsKeptAndMeasured(bool measured)
    {
        var run = Run(measured);

        new CompilationStageStarter().Start(run, "layouts", CompilerMetricStage.Layouts);

        Assert.Equal("layouts", run.Stage);
        Assert.Equal(measured ? [CompilerMetricStage.Layouts] : [], _started.Select(call => call[0]));
        Assert.Empty(_counted);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ACountGoesToTheRunsMetrics(bool measured)
    {
        new CompilationRunCounter().Count(Run(measured), "methods", 3);

        Assert.Equal(measured ? 1 : 0, _counted.Count);
        if (measured) Assert.Equal(["methods", 3L], _counted[0]);
        Assert.Empty(_started);
    }

    [Fact]
    public void ARunNeedsItsOptions() =>
        Assert.Equal("options", Assert.Throws<ArgumentNullException>(() => new CompilationRun(null!, null)).ParamName);

    [Fact]
    public void BothNeedARun()
    {
        Assert.Throws<ArgumentNullException>(() => new CompilationStageStarter().Start(null!, "layouts", CompilerMetricStage.Layouts));
        Assert.Throws<ArgumentNullException>(() => new CompilationRunCounter().Count(null!, "methods", 3));
    }

    private CompilationRun Run(bool measured) => new(EmissionFixtures.Options, measured
        ? new(StageFixtures.Recording<ICompilationMetricStageStarter>(_started),
            StageFixtures.Recording<ICompilationMetricCounterRecorder>(_counted),
            StageFixtures.Silent<ICompilationMetricReportCompleter>())
        : null);
}
