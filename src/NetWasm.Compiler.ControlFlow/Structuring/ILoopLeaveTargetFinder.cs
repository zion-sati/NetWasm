// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.ControlFlow.Structuring;

internal interface ILoopLeaveTargetFinder
{
    // The blocks outside the loop that the protected blocks it enters leave for.
    ImmutableHashSet<int> Find(ControlFlowGraph graph, ImmutableHashSet<int> loop);
}
