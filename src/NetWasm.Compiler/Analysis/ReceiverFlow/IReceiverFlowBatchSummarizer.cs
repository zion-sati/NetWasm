// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

/// <summary>Gives the summary of each body asked for, in the order asked.</summary>
internal interface IReceiverFlowBatchSummarizer
{
    IReadOnlyList<ReceiverFlowSummary> Summarize(IReadOnlyList<ReceiverFlowSummaryRequest> requests, Func<string, bool> isDispatchSite);
}
