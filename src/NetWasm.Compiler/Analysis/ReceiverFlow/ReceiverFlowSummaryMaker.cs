// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

internal sealed class ReceiverFlowSummaryMaker(IReceiverFlowSummarizerFactory summarizers) : IReceiverFlowSummaryMaker
{
    private readonly IReceiverFlowSummarizerFactory _summarizers = summarizers ?? throw new ArgumentNullException(nameof(summarizers));

    public MadeReceiverFlowSummary Make(ReceiverFlowSummaryRequest request, Func<string, bool> isDispatchSite)
    {
        ArgumentNullException.ThrowIfNull(isDispatchSite);
        var asked = ImmutableArray.CreateBuilder<(string Key, bool IsSite)>();
        var summary = _summarizers.Create(key =>
        {
            var isSite = isDispatchSite(key);
            asked.Add((key, isSite));
            return isSite;
        }).Summarize(request.Body, request.Guarded);
        return new(summary, asked.ToImmutable());
    }
}
