// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.ControlFlow.Structuring.ClosedRegions;

// Finds the blocks a region may transfer to without its structure ending at the join: the innermost loop's continue
// and break targets, which the region's sequence ends with.
internal interface IRegionTerminalFinder
{
    ImmutableHashSet<int> Find(ControlFlowStructuringState state);
}
