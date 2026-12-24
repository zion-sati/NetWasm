// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;

namespace NetWasm.Compiler.Tests.Units;

using static EarlyCutoffFixtures;

// Whether the early cutoff applies, over a fake of its preconditions: bodies alone changed, and every analyzed instance of
// an edited body adds to the program what it added last time.
public sealed class EarlyCutoffJudgeTests
{
    private readonly Preconditions _preconditions = new();

    [Fact]
    public void ConstructorRejectsMissingPreconditions() =>
        Assert.Throws<ArgumentNullException>(() => new EarlyCutoffJudge(null!));

    [Fact]
    public void RejectsAMissingObservationOrCompile()
    {
        Assert.Throws<ArgumentNullException>(() => Judge().Judge(null!, Inputs(10)));
        Assert.Throws<ArgumentNullException>(() => Judge().Judge(Observation(Inputs(10), Inputs(10)), null!));
    }

    [Fact]
    public void AnUnmetPreconditionStopsItWithItsReason()
    {
        _preconditions.Reason = "no earlier compile";
        var observation = Observation(Inputs(10), Inputs(11));

        var verdict = Judge().Judge(observation, Inputs(11));

        Assert.Equal(new EarlyCutoffVerdict(false, "no earlier compile"), verdict);
        Assert.Same(observation, _preconditions.Asked);
    }

    [Fact]
    public void AnUnchangedCompileQualifies() =>
        Assert.Equal(new EarlyCutoffVerdict(true, "nothing changed"), Judge().Judge(Observation(Inputs(10), Inputs(10)), Inputs(10)));

    [Fact]
    public void AnEditThatKeepsItsContributionQualifies() =>
        Assert.Equal(new EarlyCutoffVerdict(true, "1 analyzed instances of 1 edited bodies keep their contributions"),
            Judge().Judge(Observation(Inputs(10, contribution: 5), Inputs(11, contribution: 5)), Inputs(11, contribution: 5)));

    [Fact]
    public void AnEditThatChangesItsContributionStopsIt()
    {
        var verdict = Judge().Judge(Observation(Inputs(10, contribution: 5), Inputs(11, contribution: 6)), Inputs(11, contribution: 6));

        Assert.False(verdict.Applies);
        Assert.Contains("M changed what it adds", verdict.Reason);
    }

    // An edited method the program no longer reaches adds nothing it added before.
    [Fact]
    public void AnEditedMethodNoLongerAnalyzedStopsIt()
    {
        var verdict = Judge().Judge(Observation(Inputs(10, contribution: 5), Inputs(11)), Inputs(11));

        Assert.False(verdict.Applies);
        Assert.Contains("M is no longer analyzed", verdict.Reason, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true, "yes")]
    [InlineData(false, "no")]
    public void TheVerdictReportsItsAnswerAndReason(bool applies, string answer) =>
        Assert.Equal($"early cutoff: {answer} (because)\n", new EarlyCutoffVerdict(applies, "because").Report);

    private EarlyCutoffJudge Judge() => new(_preconditions);

    private sealed class Preconditions : IEarlyCutoffPreconditions
    {
        public string? Reason { get; set; }

        public CompilationInputObservation? Asked { get; private set; }

        public string? Unmet(CompilationInputObservation observation)
        {
            Asked = observation;
            return Reason;
        }
    }
}
