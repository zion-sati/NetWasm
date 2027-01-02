// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Analysis.Ranges;

// The slots as the instructions of one block change them.
internal sealed class RangeSlotsBuilder(RangeSlots slots)
{
    public RangeSlots Slots { get; private set; } = slots ?? throw new ArgumentNullException(nameof(slots));

    public SlotSums Sums { get; set; } = SlotSums.None;

    public IntegerRange? this[int slot]
    {
        get => Slots[slot];
        set => Slots = Slots.With(slot, value);
    }
}
