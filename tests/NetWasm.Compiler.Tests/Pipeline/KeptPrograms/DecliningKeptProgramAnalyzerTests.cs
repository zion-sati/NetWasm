// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.KeptPrograms;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Units;
using NetWasm.Compiler.Wasm.Units;
using Xunit;

namespace NetWasm.Compiler.Tests.Pipeline.KeptPrograms;

public sealed class DecliningKeptProgramAnalyzerTests
{
    [Fact]
    public void AnAnswerPasses()
    {
        var program = KeptProgramFixtures.Kept((KeptProgramFixtures.Edited, ["text"]));

        Assert.True(Analyzer(() => program).Analyze(Requests.Request).Holds(out var given, out _));

        Assert.Same(program, given);
    }

    [Fact]
    public void AnUnansweredQuestionOrDamagedDataIsAnObstacle()
    {
        Assert.Equal("the last compile does not answer: no layout", Obstacle(new UnitReplayMissException("no layout")));
        Assert.Equal("the kept compile is damaged: cut off", Obstacle(new InvalidDataException("cut off")));
    }

    [Fact]
    public void AnyOtherFailureIsTheCompiles()
    {
        Assert.Throws<InvalidOperationException>(() => Obstacle(new InvalidOperationException()));
        Assert.Throws<ArgumentNullException>("inner", static () => new DecliningKeptProgramAnalyzer(null!));
    }

    private static string Obstacle(Exception failure)
    {
        Assert.False(Analyzer(() => throw failure).Analyze(Requests.Request).Holds(out _, out var obstacle));
        return obstacle;
    }

    private static DecliningKeptProgramAnalyzer Analyzer(Func<ReachableProgram> analyzed) =>
        new(EmissionFixtures.Fake<IKeptProgramAnalyzer>((_, _) => (CutoffFinding<ReachableProgram>)analyzed()));
}
