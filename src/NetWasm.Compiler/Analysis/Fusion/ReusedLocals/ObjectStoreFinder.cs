// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.ReusedLocals;

// Goes from the stores right after a newobj to the copies of their locals, each local once.
internal sealed class ObjectStoreFinder(IReplaceableConstructionReader constructions) : IObjectStoreFinder
{
    private readonly IReplaceableConstructionReader _constructions = constructions ?? throw new ArgumentNullException(nameof(constructions));

    public IReadOnlySet<int> Find(CilMethodBody body, IReadOnlyDictionary<int, LocalUses> uses)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(uses);
        var found = new HashSet<int>();
        var holders = new Queue<int>();
        var copies = new List<(int Source, int Local, int Store)>();
        foreach (var (local, use) in uses)
        {
            foreach (var store in use.Stores.Where(static store => store > 0))
            {
                var value = body.Instructions[store - 1];
                if (value is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var source } }) copies.Add((source, local, store));
                else if (_constructions.Read(value) is not null && found.Add(store)) holders.Enqueue(local);
            }
        }

        var bySource = copies.ToLookup(static copy => copy.Source);
        while (holders.TryDequeue(out var source))
        {
            foreach (var copy in bySource[source].Where(copy => found.Add(copy.Store))) holders.Enqueue(copy.Local);
        }

        return found;
    }
}
