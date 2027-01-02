// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Contradictions;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

namespace NetWasm.Compiler.Tests.Pipeline.Stages;

public sealed class RepeatedAnalysisPlannerTests
{
    private static readonly CliTypeIdentity Color = CliTypeIdentity.Named(new("Library"), "", "Color", isValueType: true);
    private static readonly CliTypeIdentity Shape = CliTypeIdentity.Named(new("Library"), "", "Shape", isValueType: true);

    private readonly RepeatedAnalysisPlanner _planner = new();

    // The types come first, so a program that only learned of a type too late keeps its code left out.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TypesTheAnalysisDidNotKnowAreAddedToThoseItDid(bool verifies)
    {
        var attempt = new AnalysisAttempt(Settings(UntakenBranchEliminationPolicy.WholeProgram), [Color]);

        var repeated = _planner.Plan(attempt, Unsettled(Color, Shape), verifies)!;

        Assert.Same(attempt.Settings, repeated.Attempt.Settings);
        Assert.Equal([Color, Shape], repeated.Attempt.MadeTypes);
        Assert.Equal("analysis that knows [Library]Shape (not settled)", repeated.Step);
    }

    [Fact]
    public void WithNoNewTypeNoCodeIsLeftOut()
    {
        var attempt = new AnalysisAttempt(Settings(UntakenBranchEliminationPolicy.WholeProgram), [Color]);

        var repeated = _planner.Plan(attempt, Unsettled(Color), verifies: false)!;

        Assert.Equal(attempt.Settings with { UntakenBranchElimination = UntakenBranchEliminationPolicy.Disabled }, repeated.Attempt.Settings);
        Assert.Equal([Color], repeated.Attempt.MadeTypes);
        Assert.Equal("analysis with no code left out (not settled)", repeated.Step);
    }

    [Theory]
    [InlineData(true, UntakenBranchEliminationPolicy.WholeProgram)]
    [InlineData(false, UntakenBranchEliminationPolicy.Disabled)]
    public void NothingIsLeftToTryForACompileThatVerifiesItselfOrLeavesOutNoCode(bool verifies, UntakenBranchEliminationPolicy policy) =>
        Assert.Null(_planner.Plan(new(Settings(policy), []), Unsettled(), verifies));

    [Fact]
    public void NeedsAnAttemptAndWhatItFound()
    {
        Assert.Throws<ArgumentNullException>("attempt", () => _planner.Plan(null!, Unsettled(), verifies: false));
        Assert.Throws<ArgumentNullException>("unsettled",
            () => _planner.Plan(new(Settings(UntakenBranchEliminationPolicy.Disabled), []), null!, verifies: false));
    }

    private static UnsettledProgramException Unsettled(params CliTypeIdentity[] made) =>
        new(new(DiagnosticCode.CompilerInvariant, "not settled"), [.. made]);

    private static WasmOptimizationSettings Settings(UntakenBranchEliminationPolicy policy) =>
        EmissionFixtures.Settings() with { UntakenBranchElimination = policy };
}
