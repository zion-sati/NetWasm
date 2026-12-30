// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.KnownArguments;

// A delegate in a local that one instruction stores, made over a local that one instruction stores too, or over an argument
// nothing writes. In a loop both run again before the next read, as every path to it goes through both.
internal sealed class HeldDelegateTargetFinder(
    ICalledMethodResolver calledMethods,
    IDelegateMethodClassifier delegateMethods,
    IFieldRepository fields,
    IClosureDelegateCacheFinder closureCaches,
    IControlFlowGraphBuilder graphs,
    IControlFlowDominanceAnalyzer dominance,
    INonFallthroughEntryFinder entries,
    ILocalUseReader uses,
    IStoreReachDecider stores) : IHeldDelegateTargetFinder
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IDelegateMethodClassifier _delegateMethods = delegateMethods ?? throw new ArgumentNullException(nameof(delegateMethods));
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IClosureDelegateCacheFinder _closureCaches = closureCaches ?? throw new ArgumentNullException(nameof(closureCaches));
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly IControlFlowDominanceAnalyzer _dominance = dominance ?? throw new ArgumentNullException(nameof(dominance));
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly ILocalUseReader _uses = uses ?? throw new ArgumentNullException(nameof(uses));
    private readonly IStoreReachDecider _stores = stores ?? throw new ArgumentNullException(nameof(stores));

    public IReadOnlyDictionary<int, int> Find(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions;
        var found = new Dictionary<int, int>();
        var reads = Enumerable.Range(0, instructions.Length).Where(index => index > 0 && ReadsTarget(instructions, index)).ToArray();
        if (reads.Length == 0) return found;
        var uses = _uses.Read(body);
        var entered = _entries.Find(body);
        var closures = Closures(body);
        var held = reads.Where(read => !entered.Contains(instructions[read].Offset))
            .Select(read => (Read: read, Store: OnlyStore(uses, Slot(instructions[read - 1]))))
            .Where(static delegateRead => delegateRead.Store is not null)
            .Select(delegateRead => (delegateRead.Read, Store: delegateRead.Store!.Value, Target: Target(instructions, entered, closures, delegateRead.Store.Value)))
            .Where(delegateRead => delegateRead.Target is not null)
            .ToArray();
        if (held.Length == 0) return found;
        var graph = _graphs.Build(body);
        var blocks = graph.Blocks.Where(block => graph.ReachableBlocks.Contains(block.Index))
            .SelectMany(static block => block.Instructions.Select(instruction => (instruction.Offset, block.Index)))
            .ToDictionary(static pair => pair.Offset, static pair => pair.Index);
        var dominators = _dominance.Analyze(graph, graph.Entry.Index, graph.ReachableBlocks);
        foreach (var (read, store, target) in held)
        {
            if (Reaches(store, read - 1) && Unchanged(target!.Value)) found.Add(read, target.Value);
        }
        return found;

        bool Reaches(int store, int load) => blocks.ContainsKey(instructions[store].Offset) &&
            blocks.ContainsKey(instructions[load].Offset) && _stores.Reaches(body, blocks, dominators, store, load);

        bool Unchanged(int load) => instructions[load].Operation == CilOperation.LoadLocal
            ? OnlyStore(uses, Slot(instructions[load])) is { } stored && Reaches(stored, load)
            : !instructions.Any(instruction => instruction.Operation is CilOperation.StoreArgument or CilOperation.LoadArgumentAddress &&
                Slot(instruction) == Slot(instructions[load]));
    }

    private bool ReadsTarget(ImmutableArray<CilInstruction> instructions, int index) =>
        instructions[index] is { Operation: CilOperation.LoadField, Operand: CilOperand.Entity { Key: var key } } &&
        instructions[index - 1].Operation == CilOperation.LoadLocal && _fields.GetField(key).Name == "_target";

    private static int? OnlyStore(IReadOnlyDictionary<int, LocalUses> uses, int local) =>
        uses[local] is { Stores: [var store], Addresses.IsEmpty: true } ? store : null;

    // The load of the closure each delegate that a closure keeps is taken from, by the store right after it. A closure that
    // is reached through another one is in no local or argument.
    private Dictionary<int, int> Closures(CilMethodBody body)
    {
        var sequence = new InstructionSequence(body.Instructions);
        return _closureCaches.Find(body).Where(cache => sequence.Next(cache.Start) == cache.Read).ToDictionary(cache => sequence.Next(cache.Next - 1), static cache => cache.Start);
    }

    // The first load of `ldloc; ldftn; newobj; stloc` that makes a delegate and that nothing enters part way, a second copy of
    // which the closure may keep, or that of the closure that kept it before.
    private int? Target(ImmutableArray<CilInstruction> instructions, IReadOnlySet<int> entered, Dictionary<int, int> closures, int store) =>
        closures.TryGetValue(store, out var closure) ? closure :
        Creation(instructions, entered, store) is { } creation && instructions[creation].Operation == CilOperation.NewObject &&
        _calledMethods.Resolve(instructions[creation]) is { } constructor &&
        _delegateMethods.Classify(constructor) == DelegateMethodKind.Constructor &&
        Before(instructions, entered, creation) is { } function && instructions[function].Operation == CilOperation.LoadFunction &&
        Before(instructions, entered, function) is { } target &&
        instructions[target].Operation is CilOperation.LoadLocal or CilOperation.LoadArgument
            ? target
            : null;

    private static int? Creation(ImmutableArray<CilInstruction> instructions, IReadOnlySet<int> entered, int store) =>
        Before(instructions, entered, store) is { } stored && instructions[stored].Operation == CilOperation.Duplicate
            ? Before(instructions, entered, stored)
            : Before(instructions, entered, store);

    // The instruction that runs before another on every path to it, past nops, or null.
    private static int? Before(ImmutableArray<CilInstruction> instructions, IReadOnlySet<int> entered, int index)
    {
        do
        {
            if (index == 0 || entered.Contains(instructions[index].Offset)) return null;
            index--;
        }
        while (instructions[index].Operation == CilOperation.Nop);
        return index;
    }

    private static int Slot(CilInstruction instruction) => ((CilOperand.Index)instruction.Operand).Value;
}
