// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeFacts;

// A local of a reference type starts null, so a load no store reaches reads null too, and no path has to be followed.
internal sealed class SoleStoreFinder : ISoleStoreFinder
{
    public IReadOnlyDictionary<int, int> Find(ValidatedControlFlowGraph validated, StackSlotOrigins origins)
    {
        ArgumentNullException.ThrowIfNull(validated);
        ArgumentNullException.ThrowIfNull(origins);
        var instructions = validated.Graph.MethodBody.Instructions;
        var stores = new Dictionary<int, int>();
        var others = new HashSet<int>();
        for (var index = 0; index < instructions.Length; index++)
        {
            switch (instructions[index])
            {
                case { Operation: CilOperation.LoadLocalAddress, Operand: CilOperand.Index { Value: var exposed } }:
                    others.Add(exposed);
                    break;
                case { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var local }, Offset: var offset }:
                    if (validated.InstructionEntryStacks.TryGetValue(offset, out var stack) &&
                        origins.Producer(offset, stack.Length - 1) is { } producer &&
                        instructions[producer].Operation == CilOperation.LoadNull)
                    {
                        break;
                    }
                    if (!stores.TryAdd(local, index)) others.Add(local);
                    break;
            }
        }
        foreach (var other in others)
        {
            stores.Remove(other);
        }
        return stores;
    }
}
