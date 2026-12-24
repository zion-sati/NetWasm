// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.ControlFlow.Structuring.ClosedRegions;

// The reserved blocks are those the exception-region and dispatcher steps structure (protected regions' entries,
// dispatchers' blocks, loop headers), the active dispatcher's blocks, which the sequence builder continues through the
// dispatcher, and the loop's break and continue targets. Asked block by block of the state as it is, so a step pays for
// the blocks it visits; a copy of them all at every step made structuring grow with the method squared. The steps ask
// before they structure anything, while the state is as it was when they began.
internal sealed class ReservedBlockClassifier : IReservedBlockClassifier
{
    public bool IsReserved(ControlFlowStructuringState state, int block, ImmutableHashSet<int> terminals) =>
        state.ExceptionGroupsByEntry.ContainsKey(block) ||
        state.DispatchersByNode.ContainsKey(block) ||
        state.LoopsByHeader.ContainsKey(block) && !state.SuppressedLoopHeaders.Contains(block) ||
        state.ActiveDispatchers.TryPeek(out var active) && active.Contains(block) ||
        terminals.Contains(block);
}
