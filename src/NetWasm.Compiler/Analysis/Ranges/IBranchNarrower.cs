// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0


namespace NetWasm.Compiler.Analysis.Ranges;

internal interface IBranchNarrower
{
    // Narrows the compared values' slots to what an edge's comparison allows; false when no values allow it.
    bool Narrow(RangeSlotsBuilder slots, RangeValue[] compared, RangeComparison relation);
}
