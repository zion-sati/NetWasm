// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.ControlFlow.Structuring;

internal interface IContinuationExtentFinder
{
    // Where the code a protected block's continuations start at ends: the boundary, or the method's end. Their code may
    // begin before a target, from start on (a bottom-tested loop's body before its condition).
    int End(ControlFlowGraph graph, IReadOnlyCollection<int> targets, int start, int boundary, int methodEnd);
}
