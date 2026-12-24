// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// The shuffles among the sites whose indices are a constant vector, taken from the instruction right before the call: a
// constant vector (LoadVector128, which ConstantVectorRewriter makes of a Create of constants), or the load of a local whose
// latest store took one, as an inlined helper's parameter does (the inliner stores the arguments last first, so the other
// arguments' values may sit between the constant and its store). The local is never address-taken, and no branch or protected
// region enters between the constant and the call, so each path to the call passes both.
internal sealed class ConstantShuffleIndexFinder(
    IAddressTakenLocalFinder addressTaken,
    INonFallthroughEntryFinder entries,
    IStoredVectorProducerFinder producers) : IConstantShuffleIndexFinder
{
    private readonly IAddressTakenLocalFinder _addressTaken = addressTaken ?? throw new ArgumentNullException(nameof(addressTaken));
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly IStoredVectorProducerFinder _producers = producers ?? throw new ArgumentNullException(nameof(producers));

    public ImmutableArray<ConstantShuffle> Find(CilMethodBody body, ImmutableArray<ShuffleSite> sites)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (sites.IsDefaultOrEmpty) return [];
        var instructions = body.Instructions;
        var entries = _entries.Find(body);
        var addressed = _addressTaken.Find(body);
        var runs = new int[instructions.Length];
        var stores = new Dictionary<int, int>();
        var candidates = new List<Candidate>();
        var pending = new List<int>();
        var next = 0;
        // The straight-line run each instruction is in: a new one starts wherever control can enter other than by
        // falling in. Two instructions in one run see the same values from each other.
        for (int index = 0, run = 0; index < instructions.Length && next < sites.Length; index++)
        {
            if (entries.Contains(instructions[index].Offset)) run++;
            runs[index] = run;
            if (instructions[index] is { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index stored })
            {
                stores[stored.Value] = index;
            }
            if (sites[next].Index != index)
            {
                continue;
            }
            var site = sites[next++];
            if (instructions[index - 1].Operation == CilOperation.LoadVector128)
            {
                candidates.Add(new Candidate(site, index - 1, null));
            }
            else if (instructions[index - 1] is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index loaded } &&
                !addressed.Contains(loaded.Value) &&
                stores.TryGetValue(loaded.Value, out var store))
            {
                candidates.Add(new Candidate(site, null, store));
                pending.Add(store);
            }
        }
        var producerOfStore = _producers.Find(body, pending);
        var found = ImmutableArray.CreateBuilder<ConstantShuffle>();
        foreach (var (site, direct, store) in candidates)
        {
            var producer = direct ?? (producerOfStore.TryGetValue(store!.Value, out var stored) ? stored : (int?)null);
            if (producer is { } at &&
                instructions[at] is { Operation: CilOperation.LoadVector128, Operand: CilOperand.VectorBytes indices } &&
                runs[at] == runs[site.Index])
            {
                found.Add(new ConstantShuffle(site.Index, site.LaneSize, indices));
            }
        }
        return found.ToImmutable();
    }

    // A site and where its indices come from: the instruction right before it, or the store of the local it loads.
    private readonly record struct Candidate(ShuffleSite Site, int? Producer, int? Store);
}
