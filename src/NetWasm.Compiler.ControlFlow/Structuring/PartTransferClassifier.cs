// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ControlFlow.Structuring;

// A valid protected transfer can only advance to the next nested try part at its entry block; a later continuation can
// still return to an earlier part and require dynamic nesting.
internal sealed class PartTransferClassifier : IPartTransferClassifier
{
    public bool Crosses(int[] partStarts, int from, int to)
    {
        var fromPart = FindPart(partStarts, from);
        var toPart = FindPart(partStarts, to);
        return fromPart != toPart && !(toPart == fromPart + 1 && to == partStarts[toPart]);
    }

    // The last part that starts at or before the offset, by binary search over the parts' starts in offset order.
    private static int FindPart(int[] partStarts, int offset)
    {
        var low = 1;
        var high = partStarts.Length;
        while (low < high)
        {
            var middle = low + ((high - low) >> 1);
            if (partStarts[middle] <= offset) low = middle + 1;
            else high = middle;
        }
        return low - 1;
    }
}
