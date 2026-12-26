// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.ControlFlow;
using static NetWasm.Compiler.Tests.Analysis.Constants.ConstantArgumentProgramReducerTests;

namespace NetWasm.Compiler.Tests.Analysis.ReceiverFlow;

public sealed class ReceiverFlowSummaryMakerTests
{
    // What the summary asked is what says whether it still holds later (ReceiverFlowSummaryMemo).
    [Fact]
    public void KeepsEachCallTheSummaryAskedAboutWithItsAnswer()
    {
        var request = new ReceiverFlowSummaryRequest(Managed(), new Dictionary<int, int> { [4] = 0 });
        var summary = new ReceiverFlowSummary([], [], [], [], []);
        var maker = new ReceiverFlowSummaryMaker(new Summarizers(request, summary));

        var made = maker.Make(request, static key => key == "M@4");

        Assert.Same(summary, made.Summary);
        Assert.Equal([("M@4", true), ("M@9", false)], made.Asked);
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>("summarizers", () => new ReceiverFlowSummaryMaker(null!));
        Assert.Throws<ArgumentNullException>("summarizers", () => new ReceiverFlowBatchSummarizerFactory(null!));
        var request = new ReceiverFlowSummaryRequest(Managed(), null);
        var maker = new ReceiverFlowSummaryMaker(new Summarizers(request, new([], [], [], [], [])));
        Assert.Throws<ArgumentNullException>("isDispatchSite", () => maker.Make(request, null!));
    }

    private sealed class Summarizers(ReceiverFlowSummaryRequest expected, ReceiverFlowSummary summary) : IReceiverFlowSummarizerFactory
    {
        public IReceiverFlowSummarizer Create(Func<string, bool> isDispatchSite) => new Summarizer(expected, summary, isDispatchSite);
    }

    private sealed class Summarizer(ReceiverFlowSummaryRequest expected, ReceiverFlowSummary summary, Func<string, bool> isDispatchSite)
        : IReceiverFlowSummarizer
    {
        public ReceiverFlowSummary Summarize(ManagedMethodBody body, IReadOnlyDictionary<int, int>? guarded = null)
        {
            Assert.Same(expected.Body, body);
            Assert.Same(expected.Guarded, guarded);
            Assert.True(isDispatchSite("M@4"));
            Assert.False(isDispatchSite("M@9"));
            return summary;
        }
    }
}
