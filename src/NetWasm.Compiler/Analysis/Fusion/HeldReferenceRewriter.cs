// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// An object, or the address of a field in it, kept in a local, as inlining a method leaves its `this`, is loaded from where
// it came from at each load of the local, where object replacement can follow it. The local's one store runs before each
// load, and the object comes from an argument the body never changes, or a local whose one store runs before it is loaded
// here, so the value is the same. It is still taken where it was, and dropped, for the exception a null object gives there.
// A pinned local keeps its store, and so its loads: it alone may keep the object while a pointer into it is used.
internal sealed class HeldReferenceRewriter(
    IControlFlowGraphBuilder graphs,
    IControlFlowDominanceAnalyzer dominance,
    INonFallthroughEntryFinder entries,
    ILocalUseReader uses,
    IStoreReachDecider stores) : IMethodRewriteRule
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly IControlFlowDominanceAnalyzer _dominance = dominance ?? throw new ArgumentNullException(nameof(dominance));
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly ILocalUseReader _uses = uses ?? throw new ArgumentNullException(nameof(uses));
    private readonly IStoreReachDecider _stores = stores ?? throw new ArgumentNullException(nameof(stores));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions;
        var uses = _uses.Read(body);
        var entered = _entries.Find(body);
        var kept = uses
            .Where(pair => !body.PinnedLocals.Contains(pair.Key) &&
                body.Locals[pair.Key] is CliValueKind.ManagedReference or CliValueKind.ManagedAddress &&
                pair.Value is { Stores.Length: 1, Addresses.IsEmpty: true, Loads.IsEmpty: false })
            .Select(pair => (Uses: pair.Value, Store: pair.Value.Stores[0], First: FirstOf(instructions, entered, pair.Value.Stores[0])))
            .Where(static held => held.First is not null)
            .OrderBy(static held => held.Store)
            .ToArray();
        if (kept.Length == 0) return body;
        var graph = _graphs.Build(body);
        var blocks = graph.Blocks.Where(block => graph.ReachableBlocks.Contains(block.Index))
            .SelectMany(static block => block.Instructions.Select(instruction => (instruction.Offset, block.Index)))
            .ToDictionary(static pair => pair.Offset, static pair => pair.Index);
        var dominators = _dominance.Analyze(graph, graph.Entry.Index, graph.ReachableBlocks);
        List<CilInstruction>[]? replacements = null;
        // The loads the rewritten ones repeat.
        var repeated = new HashSet<int>();
        foreach (var (held, store, start) in kept)
        {
            var first = start!.Value;
            // Something kept here that a store further up already gave to others is left for the next time.
            if (held.Loads.Any(repeated.Contains) || !Unchanged(first) || !held.Loads.All(load => Reaches(store, load))) continue;
            replacements ??= [.. instructions.Select(static instruction => new List<CilInstruction> { instruction })];
            // The load it starts from may itself be of a local already rewritten, and is then what that one held.
            List<CilInstruction> taken = [.. replacements[first],
                .. instructions[(first + 1)..store].Where(static instruction => instruction.Operation != CilOperation.Nop)];
            foreach (var load in held.Loads) replacements[load] = [.. taken];
            replacements[store] = [instructions[store] with { Operation = CilOperation.Pop, Operand = new CilOperand.None() }];
            repeated.Add(first);
        }
        return replacements is null ? body : RenumberedInstructions.Splice(body, replacements);

        bool Reaches(int store, int load) => blocks.ContainsKey(instructions[store].Offset) &&
            blocks.ContainsKey(instructions[load].Offset) && _stores.Reaches(body, blocks, dominators, store, load);

        bool Unchanged(int load)
        {
            var source = ((CilOperand.Index)instructions[load].Operand).Value;
            return instructions[load].Operation == CilOperation.LoadLocal
                ? uses[source] is { Stores: [var stored], Addresses.IsEmpty: true } && Reaches(stored, load)
                : !instructions.Any(instruction =>
                    instruction.Operation is CilOperation.StoreArgument or CilOperation.LoadArgumentAddress &&
                    instruction.Operand is CilOperand.Index { Value: var changed } && changed == source);
        }
    }

    // The load of the object the instruction stores, or stores the address of a field in, or null. A type test every
    // object passes leaves a nop between them.
    private static int? FirstOf(ImmutableArray<CilInstruction> instructions, IReadOnlySet<int> entered, int store)
    {
        for (var index = store; index > 0 && !entered.Contains(instructions[index].Offset); index--)
        {
            switch (instructions[index - 1].Operation)
            {
                case CilOperation.LoadLocal or CilOperation.LoadArgument:
                    return index - 1;
                case CilOperation.LoadFieldAddress or CilOperation.Nop:
                    break;
                default:
                    return null;
            }
        }

        return null;
    }
}
