// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Arrays.GuardedIndexes;

internal sealed class HeldSlotsReader(
    IStackValueOriginAnalysis origins,
    IStoredSlotReader stores,
    IAddressTakenVariableFinder addressTaken) : IHeldSlotsReader
{
    private readonly IStackValueOriginAnalysis _origins = origins ?? throw new ArgumentNullException(nameof(origins));
    private readonly IStoredSlotReader _stores = stores ?? throw new ArgumentNullException(nameof(stores));
    private readonly IAddressTakenVariableFinder _addressTaken = addressTaken ?? throw new ArgumentNullException(nameof(addressTaken));

    public HeldSlots Read(ValidatedControlFlowGraph controlFlow)
    {
        ArgumentNullException.ThrowIfNull(controlFlow);
        var graph = controlFlow.Graph;
        var instructions = graph.MethodBody.Instructions;
        var blockOf = graph.Blocks.SelectMany(static block => block.Instructions, static (block, instruction) => (instruction.Offset, block.Index))
            .ToDictionary(static place => place.Offset, static place => place.Index);
        var stored = Enumerable.Range(0, instructions.Length)
            .Select(place => (Slot: _stores.Read(instructions[place]), Place: place))
            .Where(static store => store.Slot is not null)
            .GroupBy(static store => store.Slot!.Value, static store => store.Place)
            .ToDictionary(static stores => stores.Key, static stores => stores.ToImmutableArray());
        return new(instructions, _origins.Analyze(controlFlow),
            [.. instructions.Select(instruction => blockOf[instruction.Offset])], stored, _addressTaken.Find(instructions));
    }
}
