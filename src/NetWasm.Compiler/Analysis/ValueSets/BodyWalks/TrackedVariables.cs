// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

// What a body's followed locals and arguments hold, block by block: a load in a block that stores the variable first reads
// that store, and any other reads the block's node for the variable, which each block before it feeds. Only the nodes
// something reads are made, each fed once by each block before its own. Past the body's allowance of them, a read takes the
// variable's one node for the whole body.
internal sealed class TrackedVariables
{
    // The nodes and the edges that feed them stay within this many times the body's blocks and edges.
    internal const int Allowance = 64;

    // For a second look: a body with no more variables than this has each of them followed in every block.
    internal const int CloserAllowance = 4096;

    private readonly ControlFlowGraph _graph;
    private readonly string _method;
    private readonly IReadOnlyDictionary<TrackedVariable, CliTypeIdentity> _followed;
    // Those with a node for everything the body stores into them.
    private readonly HashSet<TrackedVariable> _whole = [];
    private readonly List<(int Block, int Part, TrackedVariable Variable, ValueSource Source)> _stores = [];
    private readonly Dictionary<(int Block, TrackedVariable Variable), ValueSlot> _current = [];
    private readonly Queue<(int Block, TrackedVariable Variable)> _entries = new();
    // Identities below zero are block entries', so they never meet the walk's own.
    private int _identity;
    private long _allowed;

    internal TrackedVariables(ControlFlowGraph graph, string method, IReadOnlyDictionary<TrackedVariable, CliTypeIdentity> followed, int allowance)
    {
        (_graph, _method, _followed) = (graph, method, followed);
        _allowed = allowance * graph.Blocks.Sum(block => (long)Cost(block.Index));
    }

    // The type of a followed variable; null for one the analysis does not follow.
    internal CliTypeIdentity? TypeOf(TrackedVariable variable) => _followed.GetValueOrDefault(variable);

    // What a followed variable holds now, as the walk of the block goes.
    internal ValueSlot Load(int block, TrackedVariable variable)
    {
        if (_current.TryGetValue((block, variable), out var slot)) return slot;
        slot = new(ValueSource.Of(Read(block, variable)), --_identity);
        _current.Add((block, variable), slot);
        return slot;
    }

    internal void Store(int block, int part, TrackedVariable variable, ValueSlot slot)
    {
        _stores.Add((block, part, variable, slot.Source));
        _current[(block, variable)] = slot;
    }

    // The edges that feed the nodes read, once every block was walked, each with the block and its part that adds it. What a block
    // starts with is there from its first part on, and what it leaves only once its last has run: from each block before, what it
    // leaves in the variable as the narrowing says it may cross to this one. A handler is entered from anywhere in the blocks it
    // guards, so its entry holds what the whole body may store.
    internal IEnumerable<(int Block, Index Part, ValueEdge Edge)> Feed(Func<int, int, ValueSlot, ValueSource> narrow)
    {
        while (_entries.TryDequeue(out var entry))
        {
            var (block, variable) = entry;
            var node = Entry(block, variable);
            if (block == 0) yield return (block, 0, new(Initial(variable), node));
            if (_graph.HandlerEntries.Contains(block)) yield return (block, 0, new(ValueSource.Of(Whole(variable)), node));
            foreach (var before in _graph.Predecessors[block])
                yield return (before, ^1, new(narrow(before, block, Load(before, variable)), node));
            foreach (var before in _graph.FinallyPredecessors[block])
                yield return (before, ^1, new(Load(before, variable).Source, node));
        }
        TrackedVariable[] whole = [.. _whole];
        foreach (var variable in whole) yield return (0, 0, new(Initial(variable), Whole(variable)));
        foreach (var (block, part, variable, source) in _stores.Where(store => _whole.Contains(store.Variable)))
            yield return (block, part, new(source, Whole(variable)));
    }

    // The node for what the variable holds as the block starts, or its whole node once the allowance is used up.
    private ValueNodeKey Read(int block, TrackedVariable variable)
    {
        var cost = Cost(block);
        if (cost > _allowed) return Whole(variable);
        _allowed -= cost;
        _entries.Enqueue((block, variable));
        return Entry(block, variable);
    }

    private int Cost(int block) => 1 + _graph.Predecessors[block].Length + _graph.FinallyPredecessors[block].Length;

    private ValueNodeKey Whole(TrackedVariable variable)
    {
        _whole.Add(variable);
        return new(ValueNodeKind.Variable, _method, variable.Number);
    }

    // A local starts as zero, an argument as what the callers pass.
    private ValueSource Initial(TrackedVariable variable) => variable.Number >= 0
        ? ValueSource.Constant(ValueSet.Zero)
        : ValueSource.Of(new(ValueNodeKind.Parameter, _method, ~variable.Number));

    private ValueNodeKey Entry(int block, TrackedVariable variable) =>
        new(ValueNodeKind.BlockVariable, _method, block, variable.Number);
}
