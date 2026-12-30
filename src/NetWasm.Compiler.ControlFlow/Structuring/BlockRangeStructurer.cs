// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Draft;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Structuring;

// Structures the blocks that start within a range: a protected block's or a handler's (BlocksStarting finds them).
// Where that needs a dispatcher, in a whole protected block or handler that holds no region of its own, the reducible
// structurer places the range's blocks instead, when their control flow is reducible: labels route its transfers
// without a program counter. A lowered runtime-async method's body is such a range: its resumption enters code the
// first call also runs, which only labels express.
internal sealed class BlockRangeStructurer(
    IStructuredControlFlowBuilder structuredControlFlow,
    IReducibleControlFlowStructurer? reducibleControlFlow = null) : IBlockRangeStructurer
{
    private readonly IStructuredControlFlowBuilder _structuredControlFlow = structuredControlFlow ?? throw new ArgumentNullException(nameof(structuredControlFlow));

    public StructuredSequenceDraft Structure(
        ControlFlowStructuringState state,
        int offset,
        int length)
    {
        var allowed = BlocksStarting.Between(state.Graph, offset, checked(offset + length));
        var entry = state.Graph.GetBlockAtOffset(offset).Index;
        var structured = InOwnLabelScope(state, () => _structuredControlFlow.Build(state,
            entry,
            stop: null,
            allowed, new HashSet<int>()));
        return reducibleControlFlow is not null &&
            StructuredDispatcherDrafts.Contains(structured) &&
            state.Graph.RegionRanges.HoldsNoOtherRegion(offset, length) &&
            reducibleControlFlow.Structure(state.Validated, new StructuringRange(entry, allowed)) is { } labeled
                ? labeled
                : structured;
    }

    // A protected block's continuation, whose code may lie before its entry as well as after it (a bottom-tested loop's
    // body before its condition): never a whole protected block or handler, so its blocks are structured as they come,
    // from those its entry reaches in the range. At the join it stops, as an arm of a branch does where the arms meet.
    public StructuredSequenceDraft Structure(ControlFlowStructuringState state, int entry, int start, int end, int? join)
    {
        var entryBlock = state.Graph.GetBlockAtOffset(entry).Index;
        return InOwnLabelScope(state, () => _structuredControlFlow.Build(state,
            entryBlock,
            stop: join,
            BlocksStarting.ReachedBetween(state.Graph, [entryBlock], start, end, join is int met ? [met] : null),
            new HashSet<int>()));
    }

    // A range is emitted as an exception region's body, apart from the code around it.
    private static StructuredSequenceDraft InOwnLabelScope(
        ControlFlowStructuringState state,
        Func<StructuredSequenceDraft> build)
    {
        var enclosing = state.BeginLabelScope();
        try
        {
            return build();
        }
        finally
        {
            state.EndLabelScope(enclosing);
        }
    }
}
