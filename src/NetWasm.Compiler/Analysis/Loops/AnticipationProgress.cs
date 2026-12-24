// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.Loops;

// One region of a loop, its test or its body, as runs move out of it, read once from the region's start however many
// runs ask: every instruction from Start up to Reached runs before anything that could change a read (a constant, a
// load, a duplicate, a store outside every protected block, or a run moved ahead of the loop), and the moved runs, by
// first index, to their last.
internal sealed class AnticipationProgress(int start)
{
    internal int Start { get; } = start;

    internal Dictionary<int, int> Moved { get; } = [];

    internal int Reached { get; set; } = start;

    // A run moved ahead of the loop: one in the region that holds the first instruction not yet passed lets the reading
    // go on after it. The reading starts at the region's start, so a run before it leaves it where it is.
    internal void Move(int start, int end)
    {
        Moved[start] = end;
        if (start >= Start && start < Reached) Reached = Math.Max(Reached, end + 1);
    }
}
