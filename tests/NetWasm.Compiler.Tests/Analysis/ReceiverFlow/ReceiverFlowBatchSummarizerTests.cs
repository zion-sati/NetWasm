// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.ControlFlow;
using static NetWasm.Compiler.Tests.Analysis.Constants.ConstantArgumentProgramReducerTests;

namespace NetWasm.Compiler.Tests.Analysis.ReceiverFlow;

public sealed class ReceiverFlowBatchSummarizerTests
{
    // Enough bodies that they are summarized side by side (OrderedParallel).
    private const int Many = 200;

    private static readonly Func<string, bool> NoSites = static _ => false;

    [Fact]
    public void EachSummaryComesBackInItsRequestsPlaceAndTheObserverIsToldTheOnesMade()
    {
        var requests = Enumerable.Range(0, Many).Select(static _ => new ReceiverFlowSummaryRequest(Managed(), null)).ToArray();
        var maker = new Maker();
        var observer = new Observer();
        var remembered = new HashSet<ManagedMethodBody>(ReferenceEqualityComparer.Instance) { requests[3].Body, requests[150].Body };

        var summaries = new ReceiverFlowBatchSummarizer(maker, new Memo(remembered, maker), observer).Summarize(requests, NoSites);

        Assert.Equal(Many, summaries.Count);
        Assert.All(requests.Zip(summaries), pair => Assert.Same(maker.Of(pair.First.Body), pair.Second));
        Assert.Equal(Many - remembered.Count, observer.Told.Count);
        Assert.All(remembered, body => Assert.DoesNotContain(body, observer.Told));
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        var maker = new Maker();
        var memo = new Memo([], maker);
        Assert.Throws<ArgumentNullException>("maker", () => new ReceiverFlowBatchSummarizer(null!, memo, new Observer()));
        Assert.Throws<ArgumentNullException>("memo", () => new ReceiverFlowBatchSummarizer(maker, null!, new Observer()));
        Assert.Throws<ArgumentNullException>("observer", () => new ReceiverFlowBatchSummarizer(maker, memo, null!));
        var summarizer = new ReceiverFlowBatchSummarizer(maker, memo, new Observer());
        Assert.Throws<ArgumentNullException>("requests", () => summarizer.Summarize(null!, NoSites));
        Assert.Throws<ArgumentNullException>("isDispatchSite", () => summarizer.Summarize([], null!));
    }

    private sealed class Maker : IReceiverFlowSummaryMaker
    {
        private readonly Lock _gate = new();
        private readonly Dictionary<ManagedMethodBody, ReceiverFlowSummary> _made = new(ReferenceEqualityComparer.Instance);

        public ReceiverFlowSummary Of(ManagedMethodBody body)
        {
            lock (_gate)
            {
                if (!_made.TryGetValue(body, out var summary)) _made.Add(body, summary = new([], [], [], [], []));
                return summary;
            }
        }

        public MadeReceiverFlowSummary Make(ReceiverFlowSummaryRequest request, Func<string, bool> isDispatchSite)
        {
            Assert.Same(NoSites, isDispatchSite);
            return new(Of(request.Body), []);
        }
    }

    private sealed class Memo(HashSet<ManagedMethodBody> remembered, Maker maker) : IReceiverFlowSummaryMemo
    {
        public ReceiverFlowSummaryRecall Recall(ReceiverFlowSummaryRequest request, Func<string, bool> isDispatchSite,
            Func<MadeReceiverFlowSummary> make) => remembered.Contains(request.Body)
                ? new(maker.Of(request.Body), Made: false)
                : new(make().Summary, Made: true);
    }

    private sealed class Observer : IReceiverFlowSummaryObserver
    {
        private readonly Lock _gate = new();

        public HashSet<ManagedMethodBody> Told { get; } = new(ReferenceEqualityComparer.Instance);

        public void Summarized(ManagedMethodBody body, ReceiverFlowSummary summary)
        {
            lock (_gate) Assert.True(Told.Add(body));
        }
    }
}
