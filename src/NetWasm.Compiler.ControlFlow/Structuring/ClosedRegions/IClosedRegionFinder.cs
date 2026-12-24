// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.ControlFlow.Structuring.ClosedRegions;

// Finds the region an else-if chain's arm or a switch's target may be: a closed region, which the plain steps structure
// on its own and which ends at a join or at the loop's break or continue. Null when the one starting at the block is not
// closed.
internal interface IClosedRegionFinder
{
    ClosedRegion? Find(ControlFlowStructuringState state, int start, IReadOnlySet<int> entries, RegionBounds bounds);
}
