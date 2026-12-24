// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

internal sealed class ReceiverFlowBatchSummarizerFactory(IReceiverFlowSummarizerFactory summarizers) : IReceiverFlowBatchSummarizerFactory
{
    private readonly ReceiverFlowSummaryMaker _maker = new(summarizers);

    public IReceiverFlowBatchSummarizer Create(IReceiverFlowSummaryMemo memo, IReceiverFlowSummaryObserver observer) =>
        new ReceiverFlowBatchSummarizer(_maker, memo, observer);
}
