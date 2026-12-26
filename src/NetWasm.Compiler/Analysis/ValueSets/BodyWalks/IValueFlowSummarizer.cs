// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

internal interface IValueFlowSummarizer
{
    // What a body does with followed values, block by block.
    ValueFlowSummary Summarize(ManagedMethodBody body);
}
