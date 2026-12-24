// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Loops.InvariantCalls;

internal interface ILoopCallHoister
{
    // The invariant pure calls of the loop whose entry jump is at the index and whose test ends at the other.
    void Hoist(CallHoistingState state, int jump, int end);
}
