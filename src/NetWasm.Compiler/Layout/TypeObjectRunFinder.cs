// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Layout;

// One run in a program placed at once; one more for the objects each later edit of a running program added.
internal sealed class TypeObjectRunFinder : ITypeObjectRunFinder
{
    public ImmutableArray<TypeObjectRun> Find(IEnumerable<int> addresses, int size)
    {
        ArgumentNullException.ThrowIfNull(addresses);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(size);
        var runs = new List<TypeObjectRun>();
        foreach (var address in addresses.Order())
        {
            if (runs.Count != 0 && runs[^1] is var last && last.Address + last.Count * size == address)
            {
                runs[^1] = last with { Count = last.Count + 1 };
            }
            else
            {
                runs.Add(new(address, 1, size));
            }
        }
        return [.. runs];
    }
}
