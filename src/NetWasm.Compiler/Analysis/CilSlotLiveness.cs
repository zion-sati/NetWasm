// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis;

// A query finds the slot's next access in its block by search over the positions of the slot's accesses, so its cost does
// not grow with how far that access is: a block of tens of thousands of locals each stored far ahead of its read costs a
// search per query rather than a walk across the block. BlockOf has each instruction's block and BlockEnds where each
// block ends; LiveOut has the blocks each slot is live at the end of, Accesses the instructions that read or write it in
// order, and IsWrite which of those write.
internal sealed record CilSlotLiveness(
    int[] BlockOf, int[] BlockEnds, IReadOnlyDictionary<Slot, HashSet<int>> LiveOut, IReadOnlyDictionary<Slot, List<int>> Accesses,
    bool[] IsWrite)
{
    // Whether some path from the instruction at index reads the local or argument before writing it; one outside the
    // set the analysis was made for is an error.
    public bool IsLive(Slot slot, int index)
    {
        var live = LiveOut[slot];
        if (index >= BlockOf.Length) return false;
        var block = BlockOf[index];
        var positions = Accesses[slot];
        var next = NextAt(positions, index);
        if (next < positions.Count && positions[next] < BlockEnds[block]) return !IsWrite[positions[next]];
        return live.Contains(block);
    }

    // Where in the positions the first one at or after the index is, which is their count when none is.
    internal static int NextAt(List<int> positions, int index)
    {
        var found = positions.BinarySearch(index);
        return found >= 0 ? found : ~found;
    }
}
