// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Loops.ByRefVersioning;

internal sealed class StoreBypassDecider : IStoreBypassDecider
{
    public bool Decide((int Target, int Source)[] branches, int store, int read)
    {
        int low = 0, high = branches.Length;
        while (low < high)
        {
            var middle = (low + high) >>> 1;
            if (branches[middle].Target <= store) low = middle + 1;
            else high = middle;
        }
        for (var index = low; index < branches.Length && branches[index].Target <= read; index++)
        {
            if (branches[index].Source <= store) return true;
        }
        return false;
    }
}
