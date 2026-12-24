// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.ControlFlow.Structuring.ClosedRegions;

// Tells whether no region takes a block.
internal interface IReservedBlockClassifier
{
    bool IsReserved(ControlFlowStructuringState state, int block, ImmutableHashSet<int> terminals);
}
