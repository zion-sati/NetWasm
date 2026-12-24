// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;

// Locals that every store gives an allocation of one class, never exposed
// by address except as the receiver of a constrained call. Roslyn reuses
// one local for the enumerators of successive foreach loops. A load that a
// store dominates holds such an allocation.
internal sealed class ExactAllocationLocalFinder(IConstrainedReadRecognizer constrained) : IExactAllocationLocalFinder
{
    private readonly IConstrainedReadRecognizer _constrained = constrained ?? throw new ArgumentNullException(nameof(constrained));

    public IReadOnlyDictionary<int, ExactLocal> Find(
        CilMethodBody body,
        StackSlotProducers producers)
    {
        var stores = new Dictionary<int, List<int>>();
        var exposed = new HashSet<int>();
        for (var index = 0; index < body.Instructions.Length; index++)
        {
            switch (body.Instructions[index])
            {
                case { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index stored }:
                    if (!stores.TryGetValue(stored.Value, out var list)) stores[stored.Value] = list = [];
                    list.Add(index);
                    break;
                case { Operation: CilOperation.LoadLocalAddress, Operand: CilOperand.Index address }
                    when !_constrained.IsRead(body.Instructions, producers, index):
                    exposed.Add(address.Value);
                    break;
            }
        }
        var exact = new Dictionary<int, ExactLocal>();
        foreach (var (local, list) in stores)
        {
            if (!exposed.Contains(local) &&
                Allocation(body, producers, list[0]) is { } type &&
                list.Skip(1).All(store => type.Equals(Allocation(body, producers, store))))
            {
                exact[local] = new(list, type);
            }
        }
        return exact;
    }

    // The class a stored value was allocated as, following copies made by dup.
    private static CliTypeIdentity? Allocation(
        CilMethodBody body,
        StackSlotProducers producers,
        int consumer)
    {
        while (producers.FindTop(consumer) is { } producer)
        {
            switch (body.Instructions[producer])
            {
                case { Operation: CilOperation.Duplicate }:
                    consumer = producer;
                    continue;
                case { Operation: CilOperation.NewObject, Operand: CilOperand.MethodInstance { Value.DeclaringType: var type } }
                    when !type.IsValueType && type.Shape is CliTypeShape.Named or CliTypeShape.GenericInstantiation:
                    return type;
                default:
                    return null;
            }
        }
        return null;
    }
}
