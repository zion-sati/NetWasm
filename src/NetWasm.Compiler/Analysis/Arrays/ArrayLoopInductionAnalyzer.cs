// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Arrays;

// A counted loop as its users need it: a standalone guard holding exactly `i [+ k] < bound` with nothing on the stack
// at its entry, which the loop exit test reader finds continuing while Less; one write of a constant reaching the guard
// from outside the loop; and one write inside it, the counter step reader's +1, as the iteration's last effect.
internal sealed class ArrayLoopInductionAnalyzer(
    IControlFlowNaturalLoopAnalyzer loops,
    IControlFlowDominanceAnalyzer dominance,
    ILoopMethodBuilder methods,
    ILoopExitTestReader tests,
    ICounterStepReader steps) : IArrayLoopInductionAnalyzer
{
    private readonly IControlFlowNaturalLoopAnalyzer _loops = loops ??
        throw new ArgumentNullException(nameof(loops));
    private readonly IControlFlowDominanceAnalyzer _dominance = dominance ??
        throw new ArgumentNullException(nameof(dominance));
    private readonly ILoopMethodBuilder _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly ILoopExitTestReader _tests = tests ?? throw new ArgumentNullException(nameof(tests));
    private readonly ICounterStepReader _steps = steps ?? throw new ArgumentNullException(nameof(steps));

    public ImmutableArray<ArrayLoopInduction> Analyze(ValidatedControlFlowGraph controlFlow)
    {
        ArgumentNullException.ThrowIfNull(controlFlow);
        var graph = controlFlow.Graph;
        var body = graph.MethodBody;
        if (!body.ExceptionRegions.IsEmpty) return [];
        var loops = _loops.Analyze(graph, graph.Entry.Index, graph.ReachableBlocks);
        if (loops.IsEmpty) return [];
        var dominators = _dominance.Analyze(graph, graph.Entry.Index, graph.ReachableBlocks);
        var method = _methods.Build(graph, dominators, controlFlow.InstructionEntryStacks);
        var result = ImmutableArray.CreateBuilder<ArrayLoopInduction>();
        foreach (var loop in loops)
        {
            foreach (var guardIndex in loop)
            {
                var guard = graph.GetBlock(guardIndex);
                // A standalone condition block ensures the induction is tested
                // before any body effects, including on the initial iteration.
                var code = guard.Instructions.Where(i => i.Operation != CilOperation.Nop).ToArray();
                // index + c < length, as in `for (i = 0; i + 1 < a.Length; i++)`.
                var lookahead = 0;
                if (code.Length is 7 or 5 &&
                    code[1] is { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: > 0 } added } &&
                    code[2].Operation == CilOperation.Add)
                {
                    lookahead = added.Value;
                    code = [code[0], .. code[3..]];
                }
                // The bound is an array's length, or an int local, as a span's
                // length is once its struct is split.
                var arrayBound = code is [{ Operation: CilOperation.LoadLocal }, { Operation: CilOperation.LoadLocal },
                { Operation: CilOperation.LoadArrayLength }, { Operation: CilOperation.ConvertInt32 }, _];
                // The guard ends in a conditional branch, the loop exit test reader's input, and continues while Less.
                if (!arrayBound && code is not [{ Operation: CilOperation.LoadLocal }, { Operation: CilOperation.LoadLocal }, _] ||
                    code[0].Operation != CilOperation.LoadLocal ||
                    code[^1] is not { Operand: CilOperand.BranchTarget, Operation: not (CilOperation.Branch or CilOperation.Leave) } ||
                    !controlFlow.EntryStacks.TryGetValue(guardIndex, out var entry) || !entry.IsEmpty ||
                    _tests.Read(method, loop, guardIndex) is not { Relation: ComparisonRelation.Less })
                    continue;
                var index = ((CilOperand.Index)code[0].Operand).Value;
                var bound = ((CilOperand.Index)code[1].Operand).Value;
                if (body.Locals[index] != CliValueKind.I4 ||
                    (arrayBound ? body.LocalSignatureTypes[bound].Shape != CliTypeShape.SzArray : body.Locals[bound] != CliValueKind.I4))
                    continue;
                // Continuing while Less, the guard enters the body through its successor in the loop.
                var (taken, notTaken) = graph.GetConditionalTargets(guardIndex);
                var bodyEntry = loop.Contains(taken) ? taken : notTaken;
                var exit = bodyEntry == taken ? notTaken : taken;
                if (bodyEntry == guardIndex || !loop.Contains(bodyEntry) ||
                    loop.Contains(exit) || loop.Any(b => !dominators[b].Contains(guardIndex)) ||
                    // A block nothing reaches, such as the code a switch left
                    // behind its bit test, never enters the loop.
                    loop.Where(b => b != guardIndex).Any(b =>
                        graph.Predecessors[b].Any(p => !loop.Contains(p) && graph.ReachableBlocks.Contains(p))))
                    continue;
                if (body.Instructions.Any(i =>
                        i.Operation == CilOperation.LoadLocalAddress &&
                        i.Operand is CilOperand.Index exposed && (exposed.Value == index || exposed.Value == bound)) ||
                    loop.SelectMany(b => graph.GetBlock(b).Instructions).Any(i =>
                        i.Operation == CilOperation.StoreLocal && i.Operand is CilOperand.Index stored && stored.Value == bound))
                    continue;

                var writes = graph.Blocks.SelectMany(b => b.Instructions.Select((i, position) =>
                    (Block: b, Instruction: i, Position: position)))
                    .Where(item => item.Instruction.Operation == CilOperation.StoreLocal &&
                        item.Instruction.Operand is CilOperand.Index stored && stored.Value == index).ToArray();
                // One write inside the loop, and one outside whose value is the
                // index's on entering it. A write outside that reaches the guard
                // only through that one, such as a reduction fold's end on its way
                // past the loop, cannot change it. More complex initialization and
                // update paths need a separate range proof; they must not inherit
                // this canonical-loop fact.
                var increments = writes.Where(w => loop.Contains(w.Block.Index)).ToArray();
                var initial = EntryWrites(graph, loop, guardIndex, writes);
                if (initial.Length != 1 || increments.Length != 1) continue;
                var init = initial[0];
                var increment = increments[0];
                if (init.Position == 0 ||
                    init.Block.Instructions[init.Position - 1] is not
                    { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: >= 0 and var first } } ||
                    // The first test, first + lookahead, must stay within int for the guard to bound the index.
                    first > int.MaxValue - lookahead ||
                    !dominators[guardIndex].Contains(init.Block.Index) ||
                    !dominators[increment.Block.Index].Contains(bodyEntry))
                    continue;
                var store = method.BlockStarts[increment.Block.Index];
                if (_steps.Read(method.Producers, store, store + increment.Position) != new CounterStep((false, index), 1))
                    continue;
                var step = increment.Block.Instructions;
                // The update must be the last effect before returning to the
                // condition. The length bound then proves that +1 cannot wrap.
                var tail = step.Skip(increment.Position + 1)
                    .Where(i => i.Operation != CilOperation.Nop).ToArray();
                if (graph.Successors[increment.Block.Index].Length != 1 ||
                    graph.Successors[increment.Block.Index][0] != guardIndex ||
                    (tail.Length != 0 && (tail.Length != 1 || tail[0].Operation != CilOperation.Branch)))
                    continue;
                result.Add(new(index, arrayBound ? bound : -1, guardIndex, bodyEntry,
                    increment.Instruction.Offset, loop)
                {
                    Lookahead = lookahead,
                    LengthLocal = arrayBound ? -1 : bound,
                    Initial = ((CilOperand.ConstantI4)init.Block.Instructions[init.Position - 1].Operand).Value,
                });
            }
        }
        return result.ToImmutable();
    }

    // The writes outside the loop whose values reach its guard: walking back
    // from the guard's predecessors outside the loop, the last write of each
    // block that writes the index, where the walk stops. Each block is visited
    // once.
    private static (BasicBlock Block, CilInstruction Instruction, int Position)[] EntryWrites(ControlFlowGraph graph,
        ImmutableHashSet<int> loop, int guard, (BasicBlock Block, CilInstruction Instruction, int Position)[] writes)
    {
        var lastWrites = writes.Where(w => !loop.Contains(w.Block.Index))
            .GroupBy(static w => w.Block.Index)
            .ToDictionary(static group => group.Key, static group => group.MaxBy(static w => w.Position));
        var reaching = new List<(BasicBlock Block, CilInstruction Instruction, int Position)>();
        var visited = new HashSet<int>();
        var pending = new Stack<int>(graph.Predecessors[guard].Where(p => !loop.Contains(p)));
        while (pending.TryPop(out var block))
        {
            if (!visited.Add(block) || !graph.ReachableBlocks.Contains(block)) continue;
            if (lastWrites.TryGetValue(block, out var write))
            {
                reaching.Add(write);
                continue;
            }
            foreach (var predecessor in graph.Predecessors[block]) pending.Push(predecessor);
        }
        return [.. reaching];
    }
}
