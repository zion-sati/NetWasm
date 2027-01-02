// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Structuring;

internal interface IEnteredProtectedBlockFinder
{
    // The regions of the protected blocks a loop of these blocks enters.
    IReadOnlyList<CilExceptionRegion> Find(ControlFlowGraph graph, ImmutableHashSet<int> loop);
}
