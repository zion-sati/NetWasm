// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressTakenValues.BlockCopies;

internal sealed class TemporaryResolver : ITemporaryResolver
{
    public int? Resolve(int load, CopyScan scan, List<int> chain)
    {
        var temporary = ((CilOperand.Index)scan.Instructions[load].Operand).Value;
        if (!scan.Accesses.Stores.TryGetValue(temporary, out var stores) || stores is not [var store] ||
            scan.Accesses.Loads.GetValueOrDefault(temporary) != 1 || scan.Accesses.Addressed.Contains(temporary) || store > load)
        {
            return null;
        }
        for (var at = store + 1; at <= load; at++)
        {
            if (scan.Producers.Enters(at)) return null;
        }
        if (scan.Producers.FindTop(store) is not { } value) return null;
        chain.Add(load);
        chain.Add(store);
        return value;
    }
}
