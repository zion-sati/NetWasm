// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structuring.DispatcherLabels;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Structuring;

// Structures the blocks that start within a range: a protected block's or a handler's (BlocksStarting finds them).
// Where that needs a dispatcher, in a whole protected block or handler that holds no region of its own, the reducible
// structurer places the range's blocks instead, when their control flow is reducible: labels route its transfers
// without a program counter. Where they are not, or the range is no such block, each dispatcher is laid out so on its
// own if it can be (IDispatcherLabeler). A lowered runtime-async method's body is such a range: its resumption enters code the
// first call also runs, which only labels express.
internal sealed class BlockRangeStructurer(
    IStructuredControlFlowBuilder structuredControlFlow,
    IReducibleControlFlowStructurer? reducibleControlFlow = null,
    IDispatcherLabeler? dispatcherLabels = null) : IBlockRangeStructurer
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
                : Labeled(state, structured);
    }

    // A protected block's continuation, whose code may lie before its entry as well as after it (a bottom-tested loop's
    // body before its condition): never a whole protected block or handler, so its blocks are structured as they come,
    // from those its entry reaches in the range. At the join it stops, as an arm of a branch does where the arms meet, and
    // in a loop at the loop's next step and exit: a dispatcher in it would take the code from there on in otherwise.
    public StructuredSequenceDraft Structure(ControlFlowStructuringState state, int entry, int start, int end, int? join)
    {
        var entryBlock = state.Graph.GetBlockAtOffset(entry).Index;
        return Labeled(state, InOwnLabelScope(state, () => _structuredControlFlow.Build(state,
            entryBlock,
            stop: join,
            BlocksStarting.ReachedBetween(state.Graph, [entryBlock], start, end,
                [.. state.LoopContinueTargets.Take(1), .. state.LoopExitTargets.Take(1), .. join is int met ? [met] : Array.Empty<int>()]),
            new HashSet<int>())));
    }

    private StructuredSequenceDraft Labeled(ControlFlowStructuringState state, StructuredSequenceDraft structured) =>
        dispatcherLabels?.Label(state.Validated, structured) ?? structured;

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
