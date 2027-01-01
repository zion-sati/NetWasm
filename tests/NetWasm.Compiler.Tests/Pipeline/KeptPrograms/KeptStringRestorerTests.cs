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

public sealed class KeptStringRestorerTests
{
    private readonly ReachableProgram _program = Kept((Edited, ["old", "older"]), (Other, ["kept"]));

    [Fact]
    public void MethodsThatKeepTheirStringsStayAsTheyAre()
    {
        var edited = EditedMethodFixtures.Edited(Analyzed(Edited, "older", "old"), Analyzed(Other, "kept"));

        Assert.Same(edited, new KeptStringRestorer(EmissionFixtures.Fake<IStandaloneMethodAnalysisFactory>(
            static (_, _) => throw new InvalidOperationException("an analysis was made"))).Restore(Requests.Request, edited, _program));
    }

    // Each method's contribution is read again, as the last compile recorded one with its strings.
    [Fact]
    public void OtherStringsBecomeThoseOfTheKeptMethod()
    {
        var edited = EditedMethodFixtures.Edited(Analyzed(Edited, "new"), Analyzed(Other, "kept"));
        var fingerprints = EmissionFixtures.Fake<IMethodContributionFingerprinter>(static (_, arguments) =>
            new InputFingerprint((ulong)((ReachableMethodAnalysis)arguments[0]!).Instructions.Strings.Length, 1));
        var contributions = EmissionFixtures.Fake<IMethodContributionReader>(static (_, arguments) =>
            new InputFingerprint(((ReachableMethodAnalysis)arguments[0]!).Contribution.First, 2));

        var restored = new KeptStringRestorer(EmissionFixtures.Fake<IStandaloneMethodAnalysisFactory>((_, _) => new StandaloneMethodAnalysis(
            StageFixtures.Silent<NetWasm.Compiler.Analysis.EditedMethods.ISettledMethodAnalyzer>(), StageFixtures.Silent<IAnalyzedSitePlanner>(),
            fingerprints, contributions, StageFixtures.Silent<IReachableMethodAnalyzer>(), StageFixtures.Silent<IAnsweredDeclarationFinder>(),
            StageFixtures.Silent<NetWasm.Compiler.Analysis.TypeSwitches.ITypeSwitchBodyFolder>()))).Restore(Requests.Request, edited, _program);

        Assert.Equal(["old", "older"], restored.Methods[0].Instructions.Strings.Order(StringComparer.Ordinal));
        Assert.Equal(["kept"], restored.Methods[1].Instructions.Strings);
        Assert.Equal(new(2, 2), restored.Contributions[Edited.CanonicalName]);
        Assert.Equal(new(1, 2), restored.Contributions[Other.CanonicalName]);
    }
}
