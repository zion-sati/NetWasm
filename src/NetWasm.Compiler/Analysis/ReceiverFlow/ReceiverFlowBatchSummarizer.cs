// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

// A body's summary: the memo's where it still holds, else one made now, which the observer is told. A summary reads
// nothing another body's changes, so the bodies are summarized side by side.
internal sealed class ReceiverFlowBatchSummarizer(
    IReceiverFlowSummaryMaker maker,
    IReceiverFlowSummaryMemo memo,
    IReceiverFlowSummaryObserver observer) : IReceiverFlowBatchSummarizer
{
    private readonly IReceiverFlowSummaryMaker _maker = maker ?? throw new ArgumentNullException(nameof(maker));
    private readonly IReceiverFlowSummaryMemo _memo = memo ?? throw new ArgumentNullException(nameof(memo));
    private readonly IReceiverFlowSummaryObserver _observer = observer ?? throw new ArgumentNullException(nameof(observer));

    public IReadOnlyList<ReceiverFlowSummary> Summarize(
        IReadOnlyList<ReceiverFlowSummaryRequest> requests, Func<string, bool> isDispatchSite)
    {
        ArgumentNullException.ThrowIfNull(requests);
        ArgumentNullException.ThrowIfNull(isDispatchSite);
        return OrderedParallel.Map(requests.Count, index =>
        {
            var request = requests[index];
            var recall = _memo.Recall(request, isDispatchSite, () => _maker.Make(request, isDispatchSite));
            if (recall.Made) _observer.Summarized(request.Body, recall.Summary);
            return recall.Summary;
        });
    }
}
