// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.KnownArguments;

// In a copy whose argument has known type-test answers (KnownTypeAnswers) or is null or an object of a known class
// (KnownObjectOrNull, KnownExactObject), a test every object passes leaves the argument itself, so the branch C#'s
// `source is ICollection<T> c` makes tests it for null. Where only the null outcome of such a branch leads, the
// argument is null, and each load of it becomes ldnull: a callee it is passed to there then reaches a copy for null
// (KnownArgumentCallSpecializer), which often only throws. For an object of a known class that path never runs, and
// this keeps what it calls out of the program. An argument the body stores, or takes the address of, is left alone.
// Cost: one walk of the instructions and one of the dominator tree.
internal sealed class NullPathArgumentRewriter(
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks,
    IStackSlotOriginAnalyzer origins,
    IControlFlowDominanceAnalyzer dominance,
    INullTestedArgumentReader testedArguments) : IMethodRewriteRule
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly IStackSlotOriginAnalyzer _origins = origins ?? throw new ArgumentNullException(nameof(origins));
    private readonly IControlFlowDominanceAnalyzer _dominance = dominance ?? throw new ArgumentNullException(nameof(dominance));
    private readonly INullTestedArgumentReader _testedArguments =
        testedArguments ?? throw new ArgumentNullException(nameof(testedArguments));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var arguments = (body.MethodInstance?.KnownArguments?.Arguments ?? [])
            .Where(static argument => argument.Value is KnownTypeAnswers or KnownObjectOrNull or KnownExactObject)
            .Select(static argument => argument.Index).ToHashSet();
        if (arguments.Count == 0)
        {
            return body;
        }
        var addressed = new HashSet<int>();
        foreach (var instruction in body.Instructions)
        {
            if (instruction.Operand is not CilOperand.Index { Value: var index }) continue;
            if (instruction.Operation is CilOperation.StoreArgument or CilOperation.LoadArgumentAddress) arguments.Remove(index);
            else if (instruction.Operation == CilOperation.LoadLocalAddress) addressed.Add(index);
        }
        var validated = _stacks.Validate(_graphs.Build(body));
        var graph = validated.Graph;
        var producers = _origins.Analyze(validated);
        // The argument each block's entry finds null.
        var entered = new Dictionary<int, int>();
        foreach (var block in graph.ReachableBlocks)
        {
            if (_testedArguments.Read(validated, producers, block, addressed) is { } argument &&
                arguments.Contains(argument) && NullTarget(graph, block) is { } target)
            {
                entered[target] = argument;
            }
        }
        if (entered.Count == 0)
        {
            return body;
        }
        var tree = DominatorTreeWalk.Of(graph, _dominance.Analyze(graph, graph.Entry.Index, graph.ReachableBlocks));
        var nulls = new HashSet<int>();
        var pending = new Stack<(int Block, int? Entered)>();
        foreach (var root in tree.Roots) pending.Push((root, null));
        // The offsets of the loads that read null.
        var loads = new HashSet<int>();
        while (pending.TryPop(out var visit))
        {
            if (visit.Entered is { } left)
            {
                nulls.Remove(left);
                continue;
            }
            if (entered.TryGetValue(visit.Block, out var argument) && nulls.Add(argument)) pending.Push((visit.Block, argument));
            foreach (var instruction in graph.GetBlock(visit.Block).Instructions)
            {
                if (instruction is { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index { Value: var loaded } } &&
                    nulls.Contains(loaded))
                {
                    loads.Add(instruction.Offset);
                }
            }
            foreach (var child in tree.Children(visit.Block)) pending.Push((child, null));
        }
        return loads.Count == 0 ? body : body with
        {
            Instructions = [.. body.Instructions.Select(instruction => loads.Contains(instruction.Offset)
                ? instruction with { Operation = CilOperation.LoadNull, Operand = new CilOperand.None() }
                : instruction)],
        };
    }

    // The block only the branch's null outcome enters.
    private static int? NullTarget(ControlFlowGraph graph, int block)
    {
        var (taken, notTaken) = graph.GetConditionalTargets(block);
        var target = graph.GetBlock(block).Instructions[^1].Operation == CilOperation.BranchIfTrue ? notTaken : taken;
        return taken != notTaken && graph.SolePredecessor(target) is not null ? target : null;
    }
}
