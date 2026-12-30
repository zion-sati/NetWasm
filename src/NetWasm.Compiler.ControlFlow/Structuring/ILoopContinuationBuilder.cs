// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Draft;
namespace NetWasm.Compiler.ControlFlow.Structuring;

internal interface ILoopContinuationBuilder
{
    // The continuation entered at entry, over the blocks starting from start to end, up to the join.
    StructuredSequenceDraft Build(ControlFlowStructuringState state, int entry, int start, int end, LoopRegion loop, int? join);
}
