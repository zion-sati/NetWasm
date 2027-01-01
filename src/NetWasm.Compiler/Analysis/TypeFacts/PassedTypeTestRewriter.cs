// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeFacts;

// Generic code tests a type twice: C# writes `value is T item` as isinst and, where it passed, unbox.any, as T may be a value
// type. Where it is a class, the first test's result goes into a local of that type, as `value is string text` has it, and each
// test of the same variable for the same type that only runs once the first one passed reads that local instead. A variable
// that is stored there as well, or by a finally, or whose address is taken, is left alone.
// Cost: a few walks of the instructions and one of the dominator tree.
internal sealed class PassedTypeTestRewriter(
    IControlFlowGraphBuilder graphs,
    INonFallthroughEntryFinder entries,
    IAddressTakenVariableFinder addressTaken,
    IFinallyStoredVariableFinder finallyStores,
    IControlFlowDominanceAnalyzer dominance,
    ITypeTestReader tests) : IMethodRewriteRule
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly IAddressTakenVariableFinder _addressTaken = addressTaken ?? throw new ArgumentNullException(nameof(addressTaken));
    private readonly IFinallyStoredVariableFinder _finallyStores = finallyStores ?? throw new ArgumentNullException(nameof(finallyStores));
    private readonly IControlFlowDominanceAnalyzer _dominance = dominance ?? throw new ArgumentNullException(nameof(dominance));
    private readonly ITypeTestReader _tests = tests ?? throw new ArgumentNullException(nameof(tests));

    // What a test asks: whether a variable's object is of a type.
    private readonly record struct Question(bool Argument, int Variable, CliTypeIdentity Type);

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var asked = Asked(body);
        if (asked.Values.Distinct().Count() == asked.Count) return body;
        var graph = _graphs.Build(body);
        var indices = body.Instructions.Select(static (instruction, index) => (instruction.Offset, index)).ToDictionary(static pair => pair.Offset, static pair => pair.index);
        // The test that each block's only way in passed.
        var passed = new Dictionary<int, int>();
        foreach (var block in graph.ReachableBlocks)
        {
            var branch = graph.GetBlock(block).Terminator;
            if (branch.Operation is CilOperation.BranchIfTrue or CilOperation.BranchIfFalse && indices[branch.Offset] - 1 is var test &&
                asked.ContainsKey(test) && body.Instructions[test].Operation == CilOperation.IsInstance && PassedTarget(graph, block, branch) is { } target)
            {
                passed.Add(target, test);
            }
        }
        if (passed.Count == 0) return body;
        var tree = DominatorTreeWalk.Of(graph, _dominance.Analyze(graph, graph.Entry.Index, graph.ReachableBlocks));
        return Read(body, asked, Answered(graph, tree, asked, passed, indices));
    }

    // Each test of a variable, by its index.
    private Dictionary<int, Question> Asked(CilMethodBody body)
    {
        var asked = new Dictionary<int, Question>();
        var instructions = body.Instructions;
        for (var index = 1; index < instructions.Length; index++)
        {
            if (_tests.Read(instructions[index]) is { IsValueType: false } type &&
                instructions[index - 1] is { Operation: CilOperation.LoadLocal or CilOperation.LoadArgument, Operand: CilOperand.Index { Value: var variable } } load)
            {
                asked.Add(index, new(load.Operation == CilOperation.LoadArgument, variable, type));
            }
        }
        if (asked.Count < 2) return [];
        var entered = _entries.Find(body);
        var exposed = _addressTaken.Find(instructions);
        var finallyStored = _finallyStores.Find(body);
        foreach (var (index, question) in asked)
        {
            // Control that enters at the test, or at the branch on it, may bring another value.
            if (entered.Contains(instructions[index].Offset) || entered.Contains(instructions[index].NextOffset) && instructions[index].Operation == CilOperation.IsInstance ||
                exposed.Contains((question.Argument, question.Variable)) || finallyStored.Contains((question.Argument, question.Variable)))
            {
                asked.Remove(index);
            }
        }
        return asked;
    }

    private static int? PassedTarget(ControlFlowGraph graph, int block, CilInstruction branch)
    {
        var (taken, notTaken) = graph.GetConditionalTargets(block);
        var target = branch.Operation == CilOperation.BranchIfTrue ? taken : notTaken;
        return taken != notTaken && graph.SolePredecessor(target) is not null ? target : null;
    }

    // The tests that run only once another of the same question passed, each with that one.
    private static Dictionary<int, int> Answered(ControlFlowGraph graph, DominatorTreeWalk tree, Dictionary<int, Question> asked,
        Dictionary<int, int> passed, Dictionary<int, int> indices)
    {
        var stores = new Dictionary<(bool Argument, int Variable), List<int>>();
        foreach (var block in graph.ReachableBlocks.Where(tree.Covers))
        {
            foreach (var store in graph.GetBlock(block).Instructions.Where(static instruction => instruction.Operation is CilOperation.StoreLocal or CilOperation.StoreArgument))
            {
                var variable = (store.Operation == CilOperation.StoreArgument, ((CilOperand.Index)store.Operand).Value);
                if (!stores.TryGetValue(variable, out var positions)) stores.Add(variable, positions = []);
                positions.Add(tree.Position(block));
            }
        }
        var sorted = stores.ToDictionary(static pair => pair.Key, static pair => pair.Value.Order().ToArray());
        var known = new Dictionary<Question, int>();
        var answered = new Dictionary<int, int>();
        var pending = new Stack<(int Block, Question? Left)>();
        foreach (var root in tree.Roots) pending.Push((root, null));
        while (pending.TryPop(out var visit))
        {
            if (visit.Left is { } left)
            {
                known.Remove(left);
                continue;
            }
            if (passed.TryGetValue(visit.Block, out var test) && !IsStored(tree, visit.Block, sorted.GetValueOrDefault((asked[test].Argument, asked[test].Variable))) &&
                known.TryAdd(asked[test], test))
            {
                pending.Push((visit.Block, asked[test]));
            }
            foreach (var instruction in graph.GetBlock(visit.Block).Instructions)
            {
                var index = indices[instruction.Offset];
                if (asked.TryGetValue(index, out var question) && known.TryGetValue(question, out var first)) answered.Add(index, first);
            }
            foreach (var child in tree.Children(visit.Block)) pending.Push((child, null));
        }
        return answered;
    }

    private static bool IsStored(DominatorTreeWalk tree, int block, int[]? stores) =>
        stores is not null && (Array.BinarySearch(stores, tree.Position(block)) >= 0 || tree.StrictlyDominatesAny(block, stores));

    private static CilMethodBody Read(CilMethodBody body, Dictionary<int, Question> asked, Dictionary<int, int> answered)
    {
        if (answered.Count == 0) return body;
        var replacements = body.Instructions.Select(static instruction => new List<CilInstruction> { instruction }).ToArray();
        var types = new List<CliTypeIdentity>();
        foreach (var group in answered.GroupBy(static pair => pair.Value, static pair => pair.Key).OrderBy(static group => group.Key))
        {
            var local = body.Locals.Length + types.Count;
            types.Add(asked[group.Key].Type);
            replacements[group.Key].AddRange([Local(CilOperation.StoreLocal, local), Local(CilOperation.LoadLocal, local)]);
            foreach (var index in group)
            {
                replacements[index - 1] = [Local(CilOperation.LoadLocal, local)];
                replacements[index] = [];
            }
        }
        return RenumberedInstructions.Splice(body, replacements) with
        {
            Locals = [.. body.Locals, .. types.Select(static type => type.StackKind)],
            LocalSignatureTypes = [.. body.LocalSignatureTypes, .. types],
        };
    }

    private static CilInstruction Local(CilOperation operation, int local) => new(0, 1, operation, new CilOperand.Index(local));
}
