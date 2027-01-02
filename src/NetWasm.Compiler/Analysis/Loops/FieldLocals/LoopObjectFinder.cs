// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.FieldLocals;

// `var list = new List<int>()`: the local's one store takes the object right from a constructor that keeps no reference to
// it, and no one has the local's address. A loop that starts where the store has run finds the object there, not null.
internal sealed class LoopObjectFinder(
    ICalledMethodResolver calledMethods,
    ICalleeKeptAddressReader callees,
    IControlFlowGraphBuilder graphs,
    IControlFlowDominanceAnalyzer dominance) : ILoopFieldOwnerFinder
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly ICalleeKeptAddressReader _callees = callees ?? throw new ArgumentNullException(nameof(callees));
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly IControlFlowDominanceAnalyzer _dominance = dominance ?? throw new ArgumentNullException(nameof(dominance));

    public ImmutableArray<LoopFieldOwner> Find(CilMethodBody body, MethodBranchLayout layout, IReadOnlyList<RoslynLoop> loops)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(loops);
        var read = FieldOwners(body, loops);
        if (read.Count == 0) return [];
        var made = new List<(int Local, int Store, MethodInstanceModel Constructor)>();
        foreach (var (local, store) in OnlyStores(body))
        {
            if (read.Contains(local) && ConstructorOf(body, layout, store) is { } constructor && !_callees.Keeps(constructor, 0))
            {
                made.Add((local, store, constructor));
            }
        }
        if (made.Count == 0) return [];
        var graph = _graphs.Build(body);
        var dominators = _dominance.Analyze(graph, graph.Entry.Index, graph.ReachableBlocks);
        var blocks = graph.Blocks
            .SelectMany(static block => block.Instructions.Select(instruction => (instruction.Offset, block.Index)))
            .ToDictionary(static at => at.Offset, static at => at.Index);
        return [.. made.Select(item => new LoopFieldOwner(item.Local, item.Constructor.DeclaringType, [.. loops.Where(loop =>
            dominators.TryGetValue(BlockOf(loop.Jump), out var before) && before.Contains(BlockOf(item.Store)))]))];

        int BlockOf(int instruction) => blocks[body.Instructions[instruction].Offset];
    }

    // The locals of which a loop reads a field, or a struct's in one: `ldloc; ldfld` or `ldloc; ldflda`.
    private static HashSet<int> FieldOwners(CilMethodBody body, IReadOnlyList<RoslynLoop> loops) =>
    [
        .. loops
            .SelectMany(static loop => Enumerable.Range(loop.Jump + 1, loop.End - loop.Jump - 1))
            .Where(index => body.Instructions[index].Operation == CilOperation.LoadLocal &&
                body.Instructions[index + 1].Operation is CilOperation.LoadField or CilOperation.LoadFieldAddress)
            .Select(index => ((CilOperand.Index)body.Instructions[index].Operand).Value)
            .Where(local => body.LocalSignatureTypes[local].StackKind == CliValueKind.ManagedReference),
    ];

    // The locals stored once and otherwise only loaded, each with its store.
    private static IEnumerable<(int Local, int Store)> OnlyStores(CilMethodBody body) => Enumerable.Range(0, body.Instructions.Length)
        .Where(index => body.Instructions[index].Operation is CilOperation.StoreLocal or CilOperation.LoadLocalAddress)
        .GroupBy(index => ((CilOperand.Index)body.Instructions[index].Operand).Value)
        .Where(changes => changes.Count() == 1 && body.Instructions[changes.Single()].Operation == CilOperation.StoreLocal)
        .Select(static changes => (changes.Key, changes.Single()));

    // The constructor whose object the store takes, with nothing but no-ops between and no other way to the store.
    private MethodInstanceModel? ConstructorOf(CilMethodBody body, MethodBranchLayout layout, int store)
    {
        var at = store;
        while (at > 0 && !layout.Landings.Contains(body.Instructions[at].Offset))
        {
            at--;
            if (body.Instructions[at].Operation != CilOperation.Nop) break;
        }
        return body.Instructions[at].Operation == CilOperation.NewObject ? _calledMethods.Resolve(body.Instructions[at]) : null;
    }
}
