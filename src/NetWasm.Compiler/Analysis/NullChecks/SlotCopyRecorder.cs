// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.NullChecks;

// Which locals and arguments hold the same reference within a block: a store of the value loaded from a slot makes the
// slot it stores a copy of that one, until either is stored again. An inlined constructor leaves such copies: it stores
// its argument to a field, now a local, and then reads through the argument.
internal sealed class SlotCopyRecorder : ISlotCopyRecorder
{
    public void Record(Dictionary<Slot, HashSet<Slot>> copies, Slot slot, Slot? source)
    {
        ArgumentNullException.ThrowIfNull(copies);
        if (source is { } own && own == slot) return;
        if (copies.Remove(slot, out var left)) left.Remove(slot);
        if (source is not { } from) return;
        if (!copies.TryGetValue(from, out var same)) copies[from] = same = [from];
        same.Add(slot);
        copies[slot] = same;
    }
}
