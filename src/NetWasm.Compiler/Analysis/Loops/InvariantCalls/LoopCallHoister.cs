// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Analysis.Loops.InvariantCalls;

internal sealed class LoopCallHoister(
    IWrittenSlotFinder writtenSlots,
    IMovableCallFinder movableCalls,
    IOutermostCallSelector outermost,
    ICallMover mover) : ILoopCallHoister
{
    private readonly IWrittenSlotFinder _writtenSlots = writtenSlots ?? throw new ArgumentNullException(nameof(writtenSlots));
    private readonly IMovableCallFinder _movableCalls = movableCalls ?? throw new ArgumentNullException(nameof(movableCalls));
    private readonly IOutermostCallSelector _outermost = outermost ?? throw new ArgumentNullException(nameof(outermost));
    private readonly ICallMover _mover = mover ?? throw new ArgumentNullException(nameof(mover));

    public void Hoist(CallHoistingState state, int jump, int end)
    {
        var written = _writtenSlots.Find(state.Instructions, jump + 1, end);
        written.UnionWith(state.Exposed);
        _mover.Move(state, jump, _outermost.Select(_movableCalls.Find(state, jump, end, written)));
    }
}
