// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;

// Where a group's continuation starts, the loop around the group it goes on in, if any, and where its code ends. It has no
// end when it has no code: falling out of the group already goes on in that loop.
internal sealed record ContinuationTarget(int Offset, LoopRegion? Loop, int? End)
{
    // The block where the group's continuations meet, before which this one's code ends.
    public int? Join { get; init; }
}
