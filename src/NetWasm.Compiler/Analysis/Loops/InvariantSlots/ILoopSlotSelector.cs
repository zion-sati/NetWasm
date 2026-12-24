// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Loops.InvariantSlots;

internal interface ILoopSlotSelector
{
    // The slots the loop never stores that an access in it needs tested, and its range test where every array can be.
    LoopSlots Select(ShapedLoop loop, IReadOnlyList<CheckedSlotAccess> accesses, IReadOnlyDictionary<Slot, List<int>> stores,
        Arrays.LoopElementRanges? range, IReadOnlySet<Slot> excluded);
}
