// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.ValueSets;

// Which values reach which nodes: each edge carries each value once, so the work is the edges times the values they carry.
internal sealed class ValueFlowGraph
{
    private readonly Dictionary<ValueNodeKey, Node> _nodes = [];
    private readonly Queue<Node> _grown = new();

    public int NodeCount => _nodes.Count;

    public int EdgeCount { get; private set; }

    internal ValueSet Values(ValueNodeKey key) => _nodes.TryGetValue(key, out var node) ? node.Values : ValueSet.Empty;

    // Why the node holds values the analysis did not follow, the first reason to arrive; null where every value is known.
    internal string? Cause(ValueNodeKey key) => _nodes.TryGetValue(key, out var node) ? node.Cause : null;

    internal void Connect(ValueSource source, ValueNodeKey target)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (source.Node is not { } from)
        {
            Add(Get(target), source.Transform.Apply(source.Values), source.Cause);
            return;
        }
        EdgeCount++;
        var node = Get(from);
        var edge = new Edge(Get(target), source.Values, source.Transform);
        node.Edges.Add(edge);
        // The values still to propagate cross then, over this edge too.
        Cross(edge, node.Values.Except(node.Pending), node.Cause);
    }

    // The values the source gives now.
    internal ValueSet Values(ValueSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return source.Transform.Apply(source.Node is { } node ? Values(node).Intersect(source.Values) : source.Values);
    }

    // Runs the action once, as soon as the source can give one of the gate's values.
    internal void When(ValueGate gate, Action action)
    {
        ArgumentNullException.ThrowIfNull(gate);
        ArgumentNullException.ThrowIfNull(action);
        if (gate.Source.Node is not { } key)
        {
            if (Values(gate.Source).Meets(gate.Accepted)) action();
            return;
        }
        var node = Get(key);
        var opening = gate.Source.Within(gate.Accepted).Values;
        if (node.Values.Meets(opening)) action();
        else node.Waiting.Add((opening, action));
    }

    internal void Propagate()
    {
        while (_grown.TryDequeue(out var node))
        {
            var fresh = node.Pending;
            node.Pending = ValueSet.Empty;
            foreach (var edge in node.Edges) Cross(edge, fresh, node.Cause);
            if (node.Waiting.Count == 0) continue;
            var opened = node.Waiting.FindAll(waiting => fresh.Meets(waiting.Opening));
            node.Waiting.RemoveAll(waiting => fresh.Meets(waiting.Opening));
            foreach (var (_, action) in opened) action();
        }
    }

    private void Cross(Edge edge, ValueSet fresh, string? cause)
    {
        var crossing = fresh.Intersect(edge.Values);
        if (!crossing.IsEmpty) Add(edge.Target, edge.Transform.Apply(crossing), cause);
    }

    private void Add(Node node, ValueSet values, string? cause)
    {
        var fresh = values.Except(node.Values);
        if (fresh.IsEmpty) return;
        node.Cause ??= cause;
        if (node.Pending.IsEmpty) _grown.Enqueue(node);
        node.Values = node.Values.Union(fresh);
        node.Pending = node.Pending.Union(fresh);
    }

    private Node Get(ValueNodeKey key)
    {
        if (!_nodes.TryGetValue(key, out var node)) _nodes.Add(key, node = new());
        return node;
    }

    private readonly record struct Edge(Node Target, ValueSet Values, ValueTransform Transform);

    private sealed class Node
    {
        internal ValueSet Values { get; set; }

        // The values the node's edges have not carried yet.
        internal ValueSet Pending { get; set; }

        internal string? Cause { get; set; }

        internal List<Edge> Edges { get; } = [];

        // What runs once the node has one of the values.
        internal List<(ValueSet Opening, Action Action)> Waiting { get; } = [];
    }
}
