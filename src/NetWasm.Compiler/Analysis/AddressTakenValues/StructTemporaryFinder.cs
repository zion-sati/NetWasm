// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressTakenValues;

internal interface IStructTemporaryFinder
{
    // The instructions that store, read and clear each struct local that only carries its stored value to the read
    // just after the store, in body order; empty when there is none.
    ImmutableArray<int> Find(CilMethodBody body);
}

// A struct local carries one value to the instruction after its store when its one store, an stloc or a whole stobj of
// its own type through its address, is read only by the ldloc just after it (nops aside) in the same block, and its
// other uses clear it through its address (ldloca; initobj), as the newobj of an inlined struct constructor leaves
// them. A prefixed store keeps its memory semantics, and an address that reaches its store through a dup or past a
// block boundary, a clear another path enters at its initobj, and a pinned local are left alone. The stack is validated
// only for a body with a local whose use counts fit.
internal sealed class StructTemporaryFinder(ILocalUseReader uses, IControlFlowGraphBuilder graphs, ITypedStackValidator stacks)
    : IStructTemporaryFinder
{
    private readonly ILocalUseReader _uses = uses ?? throw new ArgumentNullException(nameof(uses));
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));

    public ImmutableArray<int> Find(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions;
        var candidates = _uses.Read(body)
            .Where(pair => body.LocalSignatureTypes[pair.Key].StackKind == CliValueKind.ValueType &&
                pair.Value.Loads is [_] &&
                pair.Value.Stores.Length + pair.Value.Addresses.Count(address => !Clears(instructions, address)) == 1 &&
                !body.PinnedLocals.Contains(pair.Key))
            .ToArray();
        if (candidates.Length == 0) return [];

        var producers = new StackSlotProducers(body, _stacks.Validate(_graphs.Build(body)).InstructionEntryStacks);
        var carried = new List<int>();
        foreach (var (local, use) in candidates)
        {
            if (Carried(body, local, use, producers) is { } found) carried.AddRange(found);
        }
        carried.Sort();
        return [.. carried];
    }

    // The instructions that store, read and clear the local, when it only carries its stored value to the read just
    // after the store.
    private static List<int>? Carried(CilMethodBody body, int local, LocalUses use, StackSlotProducers producers)
    {
        var instructions = body.Instructions;
        var load = use.Loads[0];
        var store = load - 1;
        while (store >= 0 && instructions[store].Operation == CilOperation.Nop) store--;
        if (store < 0) return null;
        for (var index = store + 1; index <= load; index++)
        {
            // Another path could reach the read with the local's earlier value.
            if (producers.Enters(index)) return null;
        }
        var carried = new List<int> { store, load };
        if (use.Stores is [var stored])
        {
            if (stored != store) return null;
        }
        else if (instructions[store] is not { Operation: CilOperation.StoreObject, Operand: CilOperand.TypeIdentity { Value: var type } } ||
                 !type.Equals(body.LocalSignatureTypes[local]) ||
                 store > 0 && instructions[store - 1].Operation is CilOperation.Volatile or CilOperation.Unaligned ||
                 !producers.Stacks.TryGetValue(instructions[store].Offset, out var stack) ||
                 producers.Find(store, stack.Length - 2) is not { } address ||
                 !use.Addresses.Contains(address))
        {
            return null;
        }
        else
        {
            carried.Add(address);
        }
        foreach (var address in use.Addresses)
        {
            if (!Clears(instructions, address)) continue;
            // Another path's address reaches this initobj too, and keeps it.
            if (producers.Enters(address + 1)) return null;
            carried.AddRange([address, address + 1]);
        }
        return carried;
    }

    // ldloca followed by an initobj, which takes its address unless another path enters there; an ldloca never ends a
    // body, as its value has a consumer.
    private static bool Clears(ImmutableArray<CilInstruction> instructions, int address) =>
        instructions[address + 1].Operation == CilOperation.InitializeObject;
}
