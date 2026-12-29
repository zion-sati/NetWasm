// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading;

// Of the states, those with a local that counts.
internal sealed class CountedStateLocalFinder(IStateLocalFinder states, ICountingStoreFinder counting) : IStateLocalFinder
{
    private readonly IStateLocalFinder _states = states ?? throw new ArgumentNullException(nameof(states));
    private readonly ICountingStoreFinder _counting = counting ?? throw new ArgumentNullException(nameof(counting));

    public ImmutableArray<ImmutableArray<int>> Find(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var counting = _counting.Find(body.Instructions);
        if (counting.IsEmpty) return [];
        var counted = body.Instructions.Where(instruction => counting.Contains(instruction.Offset))
            .Select(static store => ((CilOperand.Index)store.Operand).Value).ToHashSet();
        return [.. _states.Find(body).Where(state => state.Any(counted.Contains))];
    }
}
