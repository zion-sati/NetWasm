// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.NamedLocals;

// An instruction names a local, and so does a protected region that a local decides about. A pinned local counts as named:
// it keeps what it holds alive.
internal sealed class NamedLocalFinder : INamedLocalFinder
{
    public LocalSlots Find(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var named = new bool[body.Locals.Length];
        foreach (var local in body.PinnedLocals) named[local] = true;
        foreach (var region in body.ExceptionRegions)
        {
            if (region.PassThroughLocal is { } local) named[local] = true;
        }

        foreach (var instruction in body.Instructions)
        {
            if (instruction is
                {
                    Operation: CilOperation.LoadLocal or CilOperation.StoreLocal or CilOperation.LoadLocalAddress,
                    Operand: CilOperand.Index { Value: var local },
                })
            {
                named[local] = true;
            }
        }

        var index = new int[named.Length];
        var first = new List<int>();
        for (var local = 0; local < named.Length; local++)
        {
            index[local] = named[local] ? first.Count : -1;
            if (named[local]) first.Add(local);
        }

        return new(index, first);
    }
}
