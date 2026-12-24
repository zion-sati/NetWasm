// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.Loops.InvariantCalls;

internal interface ICallMover
{
    // Each call's window ahead of the loop's entry jump, its value in a new local read where the window was.
    void Move(CallHoistingState state, int jump, ImmutableArray<MovableCall> moved);
}
