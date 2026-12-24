// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

/// <summary>Summarizes one body and keeps the calls the summary asked about.</summary>
internal interface IReceiverFlowSummaryMaker
{
    MadeReceiverFlowSummary Make(ReceiverFlowSummaryRequest request, Func<string, bool> isDispatchSite);
}
