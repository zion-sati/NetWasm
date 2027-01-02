// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

/// <summary>Makes the batch summarizer of one flow, over the summaries it may take and the observer it tells.</summary>
internal interface IReceiverFlowBatchSummarizerFactory
{
    IReceiverFlowBatchSummarizer Create(IReceiverFlowSummaryMemo memo, IReceiverFlowSummaryObserver observer);
}
