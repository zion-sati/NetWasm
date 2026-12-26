// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.Keeping;
using NetWasm.Compiler.Pipeline.KeptPrograms;
using NetWasm.Compiler.Pipeline.Stages;
using NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using NetWasm.Compiler.Wasm.Units;
using static NetWasm.Compiler.Tests.Pipeline.KeptPrograms.KeptProgramFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.KeptPrograms;

public sealed class ProgramAnalysisStageTests
{
    private static readonly ReachableProgram Started = Kept((Edited, ["text"]));
    private static readonly ReachableProgram Whole = Kept((Edited, ["text"]));

    private readonly List<object?[]> _verified = [];
    private readonly List<object?[]> _kept = [];

    [Fact]
    public void ACompileStartsFromTheLastOnesProgram()
    {
        var run = StageFixtures.Run();

        Assert.Same(Started, Analyze(run, Started));
        Assert.True(run.StartsFromKeptProgram);
        Assert.Equal("analysis: from the last compile's program\n", run.AnalysisAccount);
        Assert.Same(StageFixtures.Prepared, ((EarlyCutoffRequest)Assert.Single(_kept)[0]!).Preparation);
        Assert.Empty(_verified);
    }

    [Fact]
    public void AnObstacleHasEveryMethodAnalyzed()
    {
        var run = StageFixtures.Run();

        Assert.Same(Whole, Analyze(run, CutoffFinding<ReachableProgram>.Blocked("reason")));
        Assert.False(run.StartsFromKeptProgram);
        Assert.Equal("analysis: every method (reason)\n", run.AnalysisAccount);
        Assert.Empty(_verified);
    }

    [Fact]
    public void VerificationComparesTheTwo()
    {
        var run = StageFixtures.Run(EmissionFixtures.Options with { VerifyCompiledUnits = true });

        Assert.Same(Whole, Analyze(run, Started));
        Assert.False(run.StartsFromKeptProgram);
        Assert.Equal([Started, Whole, NoRuntimeIntrinsics.Instance], Assert.Single(_verified));
    }

    // A compile without units keeps none, and one that met an obstacle later does not ask again.
    [Fact]
    public void ACompileThatCannotStartFromOneDoesNotAsk()
    {
        var run = StageFixtures.Run();
        Assert.Same(Whole, Analyze(run, Started, observed: false));
        run.AnalyzesEveryMethod = true;
        run.AnalysisAccount = "why\n";

        Assert.Same(Whole, Analyze(run, Started));
        Assert.Equal("why\n", run.AnalysisAccount);
        Assert.False(run.StartsFromKeptProgram);
        Assert.Empty(_kept);
    }

    private ReachableProgram Analyze(CompilationRun run, CutoffFinding<ReachableProgram> kept, bool observed = true) => new ProgramAnalysisStage(
        StageFixtures.Recording<IKeptProgramAnalyzer>(_kept, kept),
        EmissionFixtures.Fake<ICompilationAnalysisBuilder>(static (_, _) => new CompilationAnalysis(Whole)),
        StageFixtures.Recording<IKeptProgramVerifier>(_verified),
        EmissionFixtures.Fake<IProgramMetadataServicesFactory>(static (_, _) => EditedMethodFixtures.Metadata(intrinsics: NoRuntimeIntrinsics.Instance))).Analyze(run,
            new(StageFixtures.Metadata.Snapshot, StageFixtures.Metadata.Symbols, observed ? StageFixtures.Inputs : null), StageFixtures.Prepared);
}
