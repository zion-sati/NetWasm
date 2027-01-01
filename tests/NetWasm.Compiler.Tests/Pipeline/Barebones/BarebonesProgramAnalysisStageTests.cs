// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Pipeline.Barebones;
using NetWasm.Compiler.Pipeline.KeptPrograms;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using NetWasm.Compiler.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Pipeline.Barebones;

public sealed class BarebonesProgramAnalysisStageTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ACheckedProgramIsAnalyzedAsABarebonesOne(bool throws)
    {
        var checks = new List<object?[]>();
        var reports = new List<object?[]>();
        var analyzed = new List<object?[]>();
        var run = StageFixtures.Run();

        var program = new BarebonesProgramAnalysisStage(
            StageFixtures.Recording<IBarebonesProgramChecker>(checks, new BarebonesProgramFacts(throws)),
            StageFixtures.Recording<IHidingDeleteReporter>(reports),
            StageFixtures.Recording<IProgramAnalysisStage>(analyzed, StageFixtures.Program)).Analyze(run, StageFixtures.Metadata, StageFixtures.Prepared);

        Assert.Equal(StageFixtures.Program with { Barebones = true, BarebonesExceptions = throws }, program);
        Assert.Equal([run, StageFixtures.Metadata], Assert.Single(checks));
        Assert.Equal([StageFixtures.Metadata.Snapshot, StageFixtures.Metadata.Symbols], Assert.Single(reports));
        var call = Assert.Single(analyzed);
        Assert.Equal([run, StageFixtures.Metadata], call[..2]);
        Assert.Equal(StageFixtures.Prepared with { World = StageFixtures.Prepared.World with { Throws = throws } }, call[2]);
    }

    // A program that may not be compiled fails before its own analysis, which could fail first at one of its sites.
    [Fact]
    public void ARejectedProgramIsNotAnalyzed()
    {
        var analyzed = new List<object?[]>();
        var stage = new BarebonesProgramAnalysisStage(
            EmissionFixtures.Fake<IBarebonesProgramChecker>((_, _) => throw new InvalidOperationException("checked")),
            StageFixtures.Silent<IHidingDeleteReporter>(),
            StageFixtures.Recording<IProgramAnalysisStage>(analyzed));

        Assert.Throws<InvalidOperationException>(() => stage.Analyze(StageFixtures.Run(), StageFixtures.Metadata, StageFixtures.Prepared));

        Assert.Empty(analyzed);
    }

    [Fact]
    public void NeedsItsParts()
    {
        Assert.Throws<ArgumentNullException>("checker", () => new BarebonesProgramAnalysisStage(null!, StageFixtures.Silent<IHidingDeleteReporter>(), StageFixtures.Silent<IProgramAnalysisStage>()));
        Assert.Throws<ArgumentNullException>("analysis", () => new BarebonesProgramAnalysisStage(StageFixtures.Silent<IBarebonesProgramChecker>(), StageFixtures.Silent<IHidingDeleteReporter>(), null!));
        Assert.Throws<ArgumentNullException>("hidingDeletes", () => new BarebonesProgramAnalysisStage(
            StageFixtures.Silent<IBarebonesProgramChecker>(), null!, StageFixtures.Silent<IProgramAnalysisStage>()));
    }
}
