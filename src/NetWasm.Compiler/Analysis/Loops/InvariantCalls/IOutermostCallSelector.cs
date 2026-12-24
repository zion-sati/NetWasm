// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.Loops.InvariantCalls;

internal interface IOutermostCallSelector
{
    // The outermost windows, in the order of their calls: windows nest or lie apart, so from the last call back, one
    // inside the window taken last ends at or after its start, and goes with it.
    ImmutableArray<MovableCall> Select(ImmutableArray<MovableCall> movable);
}
