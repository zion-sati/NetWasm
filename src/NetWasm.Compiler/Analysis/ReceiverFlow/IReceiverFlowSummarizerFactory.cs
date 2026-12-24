// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

/// <summary>Makes the summarizer the receiver flow uses, over the program's dispatched calls given.</summary>
internal interface IReceiverFlowSummarizerFactory
{
    IReceiverFlowSummarizer Create(Func<string, bool> isDispatchSite);
}
