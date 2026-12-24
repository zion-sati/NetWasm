// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.ControlFlow.Structuring;

internal interface IExitJoinPathVerifier
{
    // Whether every path from the exit reaches the join, or ends the region before it, without re-entering the loop.
    bool Verify(ControlFlowGraph graph, int exit, int join, ImmutableHashSet<int> loop, ImmutableHashSet<int> allowed);
}
