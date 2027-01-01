// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

// The stack a block leaves and what it leaves in the variables go to each block after it, narrowed by the branch between
// them where it tests that value, or what a call or a type test said of it.
internal sealed class BlockValueConnector(ICarriedSlotClassifier carried) : IBlockValueConnector
{
    private readonly ICarriedSlotClassifier _carried = carried ?? throw new ArgumentNullException(nameof(carried));

    public void Connect(ValueWalk walk)
    {
        ArgumentNullException.ThrowIfNull(walk);
        foreach (var block in walk.Graph.Blocks)
        {
            if (walk.Blocks[block.Index].Left is { } left && block.Terminator.Operation != CilOperation.Leave) Connect(walk, block.Index, left);
            if (walk.Blocks[block.Index].Tested is { } tested) walk.Blocks[block.Index].Branch = Branch(walk.Graph, block.Index, tested);
        }
        foreach (var (block, part, edge) in walk.Variables.Feed((block, successor, slot) => Narrowed(walk, block, successor, slot)))
            walk.Blocks[block].Parts[part].Edges.Add(edge);
    }

    private void Connect(ValueWalk walk, int block, ValueSlot[] left)
    {
        var kinds = walk.Body.ControlFlow.EntryStacks;
        foreach (var slot in left) walk.Escape(block, slot);
        foreach (var successor in walk.Graph.Successors[block])
        {
            for (var slot = 0; slot < kinds[successor].Length; slot++)
            {
                if (!_carried.Classify(kinds[successor][slot])) continue;
                // Another height is after an instruction of unknown effect.
                walk.Blocks[block].Current.Edges.Add(new(left.Length == kinds[successor].Length
                        ? Narrowed(walk, block, successor, left[slot])
                        : ValueSource.Any("an instruction of unknown effect"),
                    new(ValueNodeKind.StackEntry, walk.Method, successor, slot)));
            }
        }
    }

    private static ValueBranch Branch(ControlFlowGraph graph, int block, ComparedValue tested) =>
        new(tested.Slot.Source, [.. graph.Successors[block].Select(successor => new ValueArm(successor, Accepted(graph, block, successor, tested.Test)))]);

    private static ValueSource Narrowed(ValueWalk walk, int block, int successor, ValueSlot slot)
    {
        if (walk.Blocks[block].Tested is not { } tested) return slot.Source;
        var arriving = tested.Slot.Source.Transform.Before(Accepted(walk.Graph, block, successor, tested.Test));
        if (tested.Slot.Identity == slot.Identity) return slot.Source with { Values = slot.Source.Values.Intersect(arriving) };
        return tested.Slot.Answered is { } answered && answered.Argument.Identity == slot.Identity
            ? slot.Source with { Values = slot.Source.Values.Intersect(answered.Before(arriving)) }
            : slot.Source;
    }

    // The tested values a branch takes to the successor: both sides of it where they are one block.
    private static ValueSet Accepted(ControlFlowGraph graph, int block, int successor, ValueTest test)
    {
        var (taken, notTaken) = graph.GetConditionalTargets(block);
        return (successor == taken ? test.Passes : ValueSet.Empty)
            .Union(successor == notTaken ? test.Fails : ValueSet.Empty);
    }
}
