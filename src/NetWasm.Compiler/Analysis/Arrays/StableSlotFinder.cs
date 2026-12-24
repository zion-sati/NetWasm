// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Arrays;

internal interface IStableSlotFinder
{
    // Loaded slots that hold one value for the whole method: never exposed by address, and never stored after entry
    // or stored once, in an entry block no branch returns to, before the block reads it. Accesses decide which hold
    // references.
    HashSet<Slot> Find(ControlFlowGraph graph, HashSet<Slot> exposed);
}

internal sealed class StableSlotFinder : IStableSlotFinder
{
    public HashSet<Slot> Find(ControlFlowGraph graph, HashSet<Slot> exposed)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(exposed);
        var body = graph.MethodBody;
        var slots = body.Instructions.Select(Loaded).OfType<Slot>()
            .Where(slot => !exposed.Contains(slot))
            .ToHashSet();
        var stores = body.Instructions.Select(Stored).OfType<Slot>().GroupBy(static slot => slot)
            .ToDictionary(static group => group.Key, static group => group.Count());
        var entry = graph.Entry;
        var reentered = !graph.Predecessors[entry.Index].IsEmpty;
        var storedOnEntry = new HashSet<Slot>();
        var readOnEntry = new HashSet<Slot>();
        foreach (var instruction in entry.Instructions)
        {
            if (Loaded(instruction) is { } read && !storedOnEntry.Contains(read)) readOnEntry.Add(read);
            if (Stored(instruction) is { } written) storedOnEntry.Add(written);
        }
        foreach (var (slot, count) in stores)
        {
            if (count != 1 || reentered || !storedOnEntry.Contains(slot) || readOnEntry.Contains(slot)) slots.Remove(slot);
        }
        return slots;
    }

    private static Slot? Loaded(CilInstruction instruction) => instruction switch
    {
        { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index local } => new(false, local.Value),
        { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index argument } => new(true, argument.Value),
        _ => null,
    };

    private static Slot? Stored(CilInstruction instruction) => instruction switch
    {
        { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index local } => new(false, local.Value),
        { Operation: CilOperation.StoreArgument, Operand: CilOperand.Index argument } => new(true, argument.Value),
        _ => null,
    };
}
