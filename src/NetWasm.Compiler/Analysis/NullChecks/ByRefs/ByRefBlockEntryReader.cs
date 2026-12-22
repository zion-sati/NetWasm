// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.NullChecks.ByRefs;

internal sealed class ByRefBlockEntryReader : IByRefBlockEntryReader
{
    public ByRefBlockState Read(ValidatedControlFlowGraph controlFlow, BasicBlock block, IReadOnlyDictionary<int, ByRefBlockExit> exits)
    {
        ArgumentNullException.ThrowIfNull(controlFlow);
        ArgumentNullException.ThrowIfNull(block);
        ArgumentNullException.ThrowIfNull(exits);
        var (witnesses, values) = Reached(controlFlow.Graph, block, exits);
        return new(Stack(controlFlow, block, exits), witnesses, values);
    }

    // A value a block starts with on its stack is non-null when every block entering it, each planned already, left a
    // non-null one there: a stack slot carries its value along each edge, as an element's address does past the check
    // of an index read between it and its store. Anything else is unknown.
    private static AddressOrigin[] Stack(ValidatedControlFlowGraph controlFlow, BasicBlock block, IReadOnlyDictionary<int, ByRefBlockExit> exits)
    {
        // Only reached blocks are planned, and the validator records the stack each of their instructions starts with.
        var entry = new AddressOrigin[controlFlow.InstructionEntryStacks[block.Instructions[0].Offset].Length];
        var predecessors = controlFlow.Graph.Predecessors[block.Index];
        if (predecessors.IsEmpty ||
            predecessors.Any(predecessor => !exits.TryGetValue(predecessor, out var exit) || exit.Stack.Count != entry.Length))
        {
            return entry;
        }
        for (var slot = 0; slot < entry.Length; slot++)
        {
            if (predecessors.All(predecessor => exits[predecessor].Stack[slot].Kind == AddressOriginKind.NonNull)) entry[slot] = AddressOrigin.NonNull;
        }
        return entry;
    }

    // The addresses a block starts knowing reached, and the values its slots hold: those its one predecessor had by its
    // end, where no finally runs on the way (a leave that exits one has its target entered from the finally's end too).
    // Blocks are planned in order and only a planned predecessor counts, so the method's entry, which control enters
    // from outside, and a handler's first block, which only its own later blocks branch to, start knowing nothing.
    private static (AddressWitnesses Witnesses, StoredValues Values) Reached(
        ControlFlowGraph graph, BasicBlock block, IReadOnlyDictionary<int, ByRefBlockExit> exits) =>
        graph.Predecessors[block.Index] is [var predecessor] && graph.FinallyPredecessors[block.Index].IsEmpty &&
        exits.TryGetValue(predecessor, out var exit)
            ? (exit.Witnesses, exit.Values)
            : (AddressWitnesses.Empty, StoredValues.Empty);
}
