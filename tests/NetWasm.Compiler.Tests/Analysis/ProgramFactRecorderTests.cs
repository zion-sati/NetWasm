// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;

namespace NetWasm.Compiler.Tests.Analysis;

// What an analysis's reducers answered: a query the program never folded answers true, as does one answered both ways,
// and the recorder of an analysis nobody reads answers every query true. A fact no reducer decides fails loudly.
public sealed class ProgramFactRecorderTests
{
    [Fact]
    public void AnswersEachQueryAsItsReducersFoldedIt()
    {
        var held = new ProgramFactAnswers(false, false, false, ["held"]);
        var recorder = new ProgramFactRecorderFactory().Create(held);
        Assert.Same(held, recorder.Held);
        Assert.Equal((true, true, true, 0), Read(recorder.Answers));

        recorder.Record(new MonitorOwnershipFolded());
        recorder.Record(new ContextChangeAnswered(false));
        recorder.Record(new StructChangesFolded());
        recorder.Record(new DirectRequestKept("caller"));
        Assert.Equal((false, false, false, 1), Read(recorder.Answers));
        Assert.Equal("caller", Assert.Single(recorder.Answers.DirectVirtualCallers));

        // Answered both ways, each in a different round.
        recorder.Record(new ContextChangeAnswered(true));
        Assert.Equal((false, true, false, 1), Read(recorder.Answers));
    }

    [Fact]
    public void AFactNoReducerDecidesFailsLoudly()
    {
        var recorder = new ProgramFactRecorderFactory().Create(null);

        Assert.Null(recorder.Held);
        Assert.Throws<ArgumentNullException>(() => recorder.Record(null!));
        var failure = Assert.Throws<ArgumentException>(() => recorder.Record(new UnknownFact()));
        Assert.Contains($"Unknown program fact {nameof(UnknownFact)}.", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AnAnalysisNobodyReadsAnswersAsOneThatFoldedNothing()
    {
        var recorder = new ProgramFactRecorderFactory().Unrecorded;
        Assert.Same(UnrecordedProgramFacts.Instance, recorder);

        recorder.Record(new MonitorOwnershipFolded());
        recorder.Record(new ContextChangeAnswered(false));

        Assert.Null(recorder.Held);
        Assert.Equal((true, true, true, 0), Read(recorder.Answers));
        Assert.Throws<ArgumentNullException>(() => recorder.Record(null!));
    }

    private static (bool OwnershipObserved, bool ContextsMayChange, bool MembersMayChangeStructs, int DirectVirtualCallers) Read(
        ProgramFactAnswers answers) =>
        (answers.OwnershipObserved, answers.ContextsMayChange, answers.MembersMayChangeStructs, answers.DirectVirtualCallers.Count);

    private sealed record UnknownFact : ProgramFact;
}
