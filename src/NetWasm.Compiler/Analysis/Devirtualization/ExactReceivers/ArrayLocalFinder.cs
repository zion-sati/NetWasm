// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;

// Locals of another declared type, such as IEnumerable<T>, that every store
// gives a value of one SZ array type, and whose address is never taken. A
// value of another such local is one of its type. A store of null, as the field
// of an object replaced by locals starts out, says nothing about the type: a
// read that sees null, or one before any store, reaches the array helper, which
// rejects it as the interface call would.
internal sealed class ArrayLocalFinder(IPushedArrayTypeReader arrays) : IArrayLocalFinder
{
    private static readonly LocalStores s_none = new(null, IsOther: false, Awaited: 0);

    private readonly IPushedArrayTypeReader _arrays = arrays ?? throw new ArgumentNullException(nameof(arrays));

    public IReadOnlyDictionary<int, CliTypeIdentity> Find(CilMethodBody body, StackSlotProducers producers)
    {
        var stores = new Dictionary<int, LocalStores>();
        var copies = new Dictionary<int, List<int>>();
        var exposed = new HashSet<int>();
        for (var index = 0; index < body.Instructions.Length; index++)
        {
            switch (body.Instructions[index])
            {
                case { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var local } }:
                    var stored = stores.GetValueOrDefault(local, s_none);
                    var value = producers.FindTop(index) is { } producer ? body.Instructions[producer] : null;
                    if (value is { Operation: CilOperation.LoadNull }) break;
                    var type = value is null ? null : _arrays.Read(body, value, ImmutableDictionary<int, CliTypeIdentity>.Empty);
                    if (type is null && value is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var source } })
                    {
                        stores[local] = stored with { Awaited = stored.Awaited + 1 };
                        if (!copies.TryGetValue(source, out var targets)) copies.Add(source, targets = []);
                        targets.Add(local);
                        break;
                    }
                    stores[local] = Add(stored, type);
                    break;
                case { Operation: CilOperation.LoadLocalAddress, Operand: CilOperand.Index { Value: var address } }:
                    exposed.Add(address);
                    break;
            }
        }

        var found = new Dictionary<int, CliTypeIdentity>();
        var pending = new Queue<int>(stores.Keys);
        while (pending.TryDequeue(out var local))
        {
            if (exposed.Contains(local) || stores[local].Type is not { } type || !found.TryAdd(local, type)) continue;
            foreach (var target in copies.GetValueOrDefault(local) ?? [])
            {
                stores[target] = Add(stores[target], type) with { Awaited = stores[target].Awaited - 1 };
                pending.Enqueue(target);
            }
        }
        return found;
    }

    private static LocalStores Add(LocalStores stores, CliTypeIdentity? type) => stores with
    {
        Given = type,
        IsOther = stores.IsOther || type is null || stores.Given is not null && !Equals(stores.Given, type),
    };

    // What the stores of one local give it: the type of the last one, whether another gives something else, and how many
    // await the local they copy.
    private sealed record LocalStores(CliTypeIdentity? Given, bool IsOther, int Awaited)
    {
        // The type every store gives.
        public CliTypeIdentity? Type => IsOther || Awaited != 0 ? null : Given;
    }
}
