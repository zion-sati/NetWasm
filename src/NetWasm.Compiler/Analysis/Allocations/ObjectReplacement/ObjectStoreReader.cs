// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

internal sealed class ObjectStoreReader : IObjectStoreReader
{
    public IReadOnlyDictionary<int, ObjectStores> Read(
        ObjectReplacementMethod method, ImmutableArray<ReplaceableAllocation> allocations, IReadOnlySet<int> locals)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(locals);
        var instructions = method.Body.Instructions;
        var numbers = allocations.Select(static (allocation, number) => (Store: allocation.Index + 1, number))
            .ToDictionary(static pair => pair.Store, static pair => pair.number);
        return method.Accesses.Of(locals)
            .Where(index => instructions[index].Operation == CilOperation.StoreLocal)
            .GroupBy(index => method.Blocks[index])
            .ToDictionary(static block => block.Key, block => new ObjectStores([.. block], [.. block.Select(Store)]));

        ObjectStore Store(int index) => numbers.TryGetValue(index, out var number)
            ? new(LocalOf(index), number, default)
            : new(LocalOf(index), null, LocalOf(index - 1));

        // A copy's is the local the load before it reads.
        int LocalOf(int index) => ((CilOperand.Index)instructions[index].Operand).Value;
    }
}
