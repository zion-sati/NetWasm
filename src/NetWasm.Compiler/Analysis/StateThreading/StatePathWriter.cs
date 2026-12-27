// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading;

// Writes each point's code in its place, with a branch where the code after it is not what it goes on to. A region
// that never ran has no code left, and goes.
internal sealed class StatePathWriter(IStateDestinationResolver destinations, IStateLayoutPlanner layouts) : IStatePathWriter
{
    private readonly IStateDestinationResolver _destinations = destinations ?? throw new ArgumentNullException(nameof(destinations));
    private readonly IStateLayoutPlanner _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));

    public CilMethodBody Write(ControlFlowGraph graph, StatePaths paths)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(paths);
        var body = graph.MethodBody;
        var end = body.Instructions[^1].NextOffset;
        var destinations = _destinations.Resolve(graph, paths);
        var layout = _layouts.Plan(graph, paths, destinations);
        var following = Following(layout);
        var code = new List<PlacedInstruction>();
        var starts = new Dictionary<StatePoint, int>();
        var offsets = new Dictionary<int, int>();
        var start = destinations[paths.Entries[0]];
        if (following[0] != start) code.Add(Branch(graph.Entry.Instructions[0], start));
        for (var index = 0; index < layout.Length; index++)
        {
            var (block, point) = layout[index];
            if (block is not null) offsets.Add(block.StartOffset, code.Count);
            // The method's end is where the places after its blocks start.
            else if (layout[index].AtEnd) offsets.TryAdd(end, code.Count);
            if (point is null) continue;
            starts.Add(point, code.Count);
            var path = paths.Paths[point];
            code.AddRange(path.Instructions.Select(static instruction => new PlacedInstruction(instruction, null)));
            if (path.Taken is not null) code[^1] = code[^1] with { Target = destinations[path.Taken] };
            if (path.Next is null) continue;
            var source = graph.Blocks[point.Block].Terminator;
            if (following[index + 1] != destinations[path.Next])
            {
                code.Add(Branch(source, destinations[path.Next]));
            }
            else if (path.Instructions.IsEmpty)
            {
                code.Add(new(source with { Operation = CilOperation.Nop, Operand = new CilOperand.None() }, null));
            }
        }
        offsets.TryAdd(end, code.Count);
        return body with
        {
            Instructions = [.. code.Select((placed, offset) => new CilInstruction(offset, offset + 1, placed.Instruction.Operation,
                placed.Target is null ? placed.Instruction.Operand : new CilOperand.BranchTarget(starts[placed.Target]))
            {
                OriginalOffset = placed.Instruction.SourceOffset,
                SequencePointOffset = placed.Instruction.SequencePointOffset,
                CallSite = placed.Instruction.CallSite,
                InlinedFrom = placed.Instruction.InlinedFrom,
                Suspends = placed.Instruction.Suspends,
            })],
            ExceptionRegions = [.. graph.ReachableRegions.Select(region => RenumberedInstructions.Region(region, offsets))],
        };
    }

    // For each place, and for the end, the first point there or after it.
    private static StatePoint?[] Following(ImmutableArray<StatePlace> layout)
    {
        var following = new StatePoint?[layout.Length + 1];
        for (var index = layout.Length - 1; index >= 0; index--) following[index] = layout[index].Point ?? following[index + 1];
        return following;
    }

    private static PlacedInstruction Branch(CilInstruction source, StatePoint target) =>
        new(source with { Operation = CilOperation.Branch, Operand = new CilOperand.None() }, target);

    // An instruction, and the point it branches to.
    private sealed record PlacedInstruction(CilInstruction Instruction, StatePoint? Target);
}
