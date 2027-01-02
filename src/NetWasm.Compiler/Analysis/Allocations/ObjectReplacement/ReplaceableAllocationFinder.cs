// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

internal sealed class ReplaceableAllocationFinder(IReplaceableConstructionReader constructions) : IReplaceableAllocationFinder
{
    private readonly IReplaceableConstructionReader _constructions = constructions ?? throw new ArgumentNullException(nameof(constructions));

    public IReadOnlyList<ReplaceableAllocation> Find(CilMethodBody body, IReadOnlySet<int> entries)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(entries);
        var allocations = new List<ReplaceableAllocation>();
        for (var index = 0; index + 1 < body.Instructions.Length; index++)
        {
            if (body.Instructions[index + 1] is { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var local } } store &&
                !entries.Contains(store.Offset) &&
                _constructions.Read(body.Instructions[index]) is { } construction)
            {
                allocations.Add(new(index, local, construction.Type, construction.Constructor, construction.Stores));
            }
        }
        return allocations;
    }
}
