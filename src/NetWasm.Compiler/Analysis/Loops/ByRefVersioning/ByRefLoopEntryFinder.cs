// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.Loops.ByRefVersioning;

internal sealed class ByRefLoopEntryFinder : IByRefLoopEntryFinder
{
    public (List<int> Entries, List<(int Target, int Source)> Nested)? Find(
        (int Target, int Source)[] branches, int head, int condition, int back)
    {
        int low = 0, high = branches.Length;
        while (low < high)
        {
            var middle = (low + high) >>> 1;
            if (branches[middle].Target < head) low = middle + 1;
            else high = middle;
        }
        var entries = new List<int>();
        var nested = new List<(int Target, int Source)>();
        for (var index = low; index < branches.Length && branches[index].Target <= back; index++)
        {
            var (target, source) = branches[index];
            if (source >= head && source <= back)
            {
                if (target < source && source != back) nested.Add((target, source));
            }
            else if (source != head - 1)
            {
                if (target != condition) return null;
                entries.Add(source);
            }
        }
        return (entries, nested);
    }
}
