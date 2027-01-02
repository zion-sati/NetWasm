// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

// The graph nodes at one end of the calls that connect: a call's or a shared hub's arguments, or a target's parameters
// and return. Each is asked of the graph once, when an edge first needs it, and kept: a call that reaches thousands of
// targets, or a target that thousands of calls reach, would otherwise hash its long name into a node key for each edge.
internal sealed class FlowEndNodes(ReceiverFlowGraph graph, string owner, FlowNodeKind value, ReferentVariable referent)
{
    private const int KindsPerPlace = 3;

    private readonly ReceiverFlowGraph _graph = graph ?? throw new ArgumentNullException(nameof(graph));
    private readonly string _owner = owner ?? throw new ArgumentNullException(nameof(owner));
    // Three nodes for each place (its value, its referent's read and its referent's write), each one more than its id;
    // zero where the graph was not asked yet.
    private int[] _nodes = [];
    private int _return;

    // The node of the argument or parameter itself. A parameter's has its type; a call's argument has none.
    internal int Value(int place, CliTypeIdentity? type)
    {
        ref var node = ref Slot(place, 0);
        if (node == 0) node = _graph.Id(new FlowNodeKey(value, _owner, place), type) + 1;
        return node - 1;
    }

    // What the locations a by-reference argument or parameter names hold, as its reader sees it.
    internal int ReferentRead(int place, CliTypeIdentity element)
    {
        ref var node = ref Slot(place, 1);
        if (node == 0) node = _graph.Id(FlowNodeKey.ReferentRead(referent, _owner, place), element) + 1;
        return node - 1;
    }

    // What is stored through a by-reference argument or parameter.
    internal int ReferentWrite(int place, CliTypeIdentity element)
    {
        ref var node = ref Slot(place, 2);
        if (node == 0) node = _graph.Id(FlowNodeKey.ReferentWrite(referent, _owner, place), element) + 1;
        return node - 1;
    }

    // What a target returns.
    internal int Return(CliTypeIdentity type)
    {
        if (_return == 0) _return = _graph.Id(new FlowNodeKey(FlowNodeKind.Return, _owner), type) + 1;
        return _return - 1;
    }

    private ref int Slot(int place, int kind)
    {
        var slot = place * KindsPerPlace + kind;
        if (slot >= _nodes.Length) Array.Resize(ref _nodes, (place + 1) * KindsPerPlace);
        return ref _nodes[slot];
    }
}
