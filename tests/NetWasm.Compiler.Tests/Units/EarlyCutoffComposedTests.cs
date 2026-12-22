// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;

namespace NetWasm.Compiler.Tests.Units;

// The early cutoff over its real actors: it applies only when bodies alone changed and every analyzed instance of
// an edited body adds to the program what it added last time.
public sealed class EarlyCutoffComposedTests
{
    private static readonly InputFingerprint Shape = EarlyCutoffFixtures.Shape;

    [Fact]
    public void ItNeedsAnEarlierCompile() =>
        Assert.Contains("no (no earlier compile)", Verdict(CompilationInputs.Empty, Inputs(10)));

    [Fact]
    public void AShapeChangeStopsIt()
    {
        var before = Inputs(10);
        var after = new CompilationInputs([new("App", new(9, 9), new(new(2, 2), Bodies(10)))]);
        Assert.Contains("changed shape", Verdict(before, after));
    }

    [Fact]
    public void OverriddenOptimizationsStopIt() =>
        Assert.Contains("managed optimizations analyze across methods", Judge().Judge(
            EarlyCutoffFixtures.Observation(Inputs(10), Inputs(11), methodLocalAnalysis: false), Inputs(11)).Report);

    [Fact]
    public void AnUnchangedCompileQualifies() =>
        Assert.Contains("yes (nothing changed)", Verdict(Inputs(10), Inputs(10)));

    [Fact]
    public void AnEditThatKeepsItsContributionQualifies() =>
        Assert.Contains("yes (1 analyzed instances of 1 edited bodies",
            Verdict(Inputs(10, contribution: 5), Inputs(11, contribution: 5)));

    [Fact]
    public void AnEditThatChangesItsContributionStopsIt() =>
        Assert.Contains("M changed what it adds",
            Verdict(Inputs(10, contribution: 5), Inputs(11, contribution: 6)));

    // An edited method the program no longer reaches adds nothing it added before.
    [Fact]
    public void AnEditedMethodNoLongerAnalyzedStopsIt() =>
        Assert.Contains("M is no longer analyzed",
            Verdict(Inputs(10, contribution: 5), Inputs(11)), StringComparison.Ordinal);

    private static string Verdict(CompilationInputs before, CompilationInputs after) =>
        Judge().Judge(EarlyCutoffFixtures.Observation(before, after), after).Report;

    private static EarlyCutoffJudge Judge() => new(new EarlyCutoffPreconditions());

    private static CompilationInputs Inputs(ulong body, ulong? contribution = null) => EarlyCutoffFixtures.Inputs(body, contribution);

    private static System.Collections.Frozen.FrozenDictionary<int, InputFingerprint> Bodies(ulong body) => EarlyCutoffFixtures.Bodies(body);
}
