// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// The instructions that load (ldloc), store (stloc) and take the address of (ldloca) one local, by index in the body, in
// body order.
internal sealed record LocalUses(ImmutableArray<int> Loads, ImmutableArray<int> Stores, ImmutableArray<int> Addresses);

internal interface ILocalUseReader
{
    // Each local the body names, with its loads, stores and addresses; a local it never names has no entry.
    IReadOnlyDictionary<int, LocalUses> Read(CilMethodBody body);
}

// One pass over the body.
internal sealed class LocalUseReader : ILocalUseReader
{
    public IReadOnlyDictionary<int, LocalUses> Read(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var uses = new Dictionary<int, (List<int> Loads, List<int> Stores, List<int> Addresses)>();
        for (var index = 0; index < body.Instructions.Length; index++)
        {
            if (body.Instructions[index] is not
                {
                    Operation: CilOperation.LoadLocal or CilOperation.StoreLocal or CilOperation.LoadLocalAddress,
                    Operand: CilOperand.Index { Value: var local },
                } instruction)
            {
                continue;
            }
            if (!uses.TryGetValue(local, out var use)) uses[local] = use = ([], [], []);
            (instruction.Operation switch
            {
                CilOperation.LoadLocal => use.Loads,
                CilOperation.StoreLocal => use.Stores,
                _ => use.Addresses,
            }).Add(index);
        }
        return uses.ToDictionary(static pair => pair.Key,
            static pair => new LocalUses([.. pair.Value.Loads], [.. pair.Value.Stores], [.. pair.Value.Addresses]));
    }
}
