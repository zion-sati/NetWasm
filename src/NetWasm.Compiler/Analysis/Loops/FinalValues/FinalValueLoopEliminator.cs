// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Loops.FinalValues;

// After the loops nothing needs have gone, a counted loop that only adds up goes too: the values it leaves are computed
// in its place, as LLVM rewrites a loop's exit values (rewriteLoopExitValues). An effect, a check that could fail or a
// value with no closed form keeps the loop, and so does a local or argument it stores whose address the method takes. A
// method with protected regions is left alone, as local liveness does not follow exceptions.
//
// Cost: the graph and its loops once, one walk of each innermost loop, and the liveness of the slots those loops store.
internal sealed class FinalValueLoopEliminator(
    IDeadLoopEliminator deadLoops,
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks,
    IControlFlowDominanceAnalyzer dominance,
    ILoopNestForestBuilder forests,
    ILoopMethodBuilder methods,
    IUniqueExitBlockFinder exits,
    ISlotAccessReader slots,
    ICilSlotLivenessAnalyzer liveness,
    ILoopIterationReader iterations,
    ILoopFinalValuePlanner planner,
    ILoopFinalValueWriter writer) : IDeadLoopEliminator
{
    private readonly IDeadLoopEliminator _deadLoops = deadLoops ?? throw new ArgumentNullException(nameof(deadLoops));
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly IControlFlowDominanceAnalyzer _dominance = dominance ?? throw new ArgumentNullException(nameof(dominance));
    private readonly ILoopNestForestBuilder _forests = forests ?? throw new ArgumentNullException(nameof(forests));
    private readonly ILoopMethodBuilder _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IUniqueExitBlockFinder _exits = exits ?? throw new ArgumentNullException(nameof(exits));
    private readonly ISlotAccessReader _slots = slots ?? throw new ArgumentNullException(nameof(slots));
    private readonly ICilSlotLivenessAnalyzer _liveness = liveness ?? throw new ArgumentNullException(nameof(liveness));
    private readonly ILoopIterationReader _iterations = iterations ?? throw new ArgumentNullException(nameof(iterations));
    private readonly ILoopFinalValuePlanner _planner = planner ?? throw new ArgumentNullException(nameof(planner));
    private readonly ILoopFinalValueWriter _writer = writer ?? throw new ArgumentNullException(nameof(writer));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        body = _deadLoops.Rewrite(body);
        var instructions = body.Instructions;
        if (!body.ExceptionRegions.IsEmpty || !instructions.Any(static instruction =>
            instruction.Operand is CilOperand.BranchTarget { Offset: var target } && target <= instruction.Offset))
        {
            return body;
        }
        var graph = _graphs.Build(body);
        var dominators = _dominance.Analyze(graph, graph.Entry.Index, graph.ReachableBlocks);
        if (_forests.Build(graph, dominators) is not { } forest) return body;
        var entryStacks = _stacks.Validate(graph).InstructionEntryStacks;
        var method = _methods.Build(graph, dominators, entryStacks);
        var addressed = instructions.Select(_slots.Read).OfType<SlotAccess>()
            .Where(static access => access.Kind == SlotAccessKind.Address).Select(static access => access.Slot).ToHashSet();
        var candidates = new List<(NaturalLoop Loop, int Exit, LoopIteration Iteration)>();
        foreach (var nest in forest.Nests.Where(static nest => nest.Height == 1))
        {
            // An innermost loop has no loop inside it.
            var loop = new NaturalLoop(nest.Header, [.. nest.Own], Lookups.NoItems<int>());
            if (_exits.Find(method, entryStacks, loop) is { } exit && _iterations.Read(method, loop) is { } iteration &&
                !iteration.Stored.Keys.Any(addressed.Contains))
            {
                candidates.Add((loop, exit, iteration));
            }
        }
        if (candidates.Count == 0) return body;
        var live = _liveness.Analyze(instructions,
            Enumerable.Range(0, instructions.Length).ToDictionary(index => instructions[index].Offset),
            candidates.SelectMany(static candidate => candidate.Iteration.Stored.Keys).Distinct());
        List<CilInstruction>[]? replacements = null;
        foreach (var (loop, exit, iteration) in candidates)
        {
            if (_planner.Plan(method, loop, iteration, slot => live.IsLive(slot, method.BlockStarts[exit])) is not { } values) continue;
            replacements ??= [.. instructions.Select(static instruction => new List<CilInstruction> { instruction })];
            foreach (var index in loop.Blocks.SelectMany(method.Indices)) replacements[index] = [];
            replacements[method.BlockStarts[loop.Header]] =
            [
                .. _writer.Write(values, body.Locals.Length),
                new(-1, -1, CilOperation.Branch, new CilOperand.BranchTarget(graph.Blocks[exit].StartOffset)),
            ];
        }
        if (replacements is null) return body;
        // Every loop's values use the same new locals, as no loop's are needed after they are stored.
        var added = Enumerable.Repeat(CliValueKind.I4, LoopFinalValueWriter.LocalCount).ToList();
        return RenumberedInstructions.Splice(body, replacements) with
        {
            MaxStack = Math.Max(body.MaxStack, LoopFinalValueWriter.StackDepth),
            Locals = body.Locals.AddRange(added),
            LocalSignatureTypes = body.LocalSignatureTypes.AddRange(added.Select(CliTypeIdentity.FromStackKind)),
        };
    }
}
