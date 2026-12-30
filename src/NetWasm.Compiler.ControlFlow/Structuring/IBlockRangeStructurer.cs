// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Draft;
namespace NetWasm.Compiler.ControlFlow.Structuring;

internal interface IBlockRangeStructurer
{
    StructuredSequenceDraft Structure(
        ControlFlowStructuringState state,
        int offset,
        int length);

    // The blocks starting from start to end, entered at entry, which need not be the first of them, up to the join, where
    // the code goes on after them.
    StructuredSequenceDraft Structure(
        ControlFlowStructuringState state,
        int entry,
        int start,
        int end,
        int? join);
}
