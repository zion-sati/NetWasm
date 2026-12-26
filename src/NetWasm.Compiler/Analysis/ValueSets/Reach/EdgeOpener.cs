// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Analysis.ValueSets.Reach;

internal sealed class EdgeOpener(ValueFlowGraph graph) : IEdgeOpener
{
    private readonly ValueFlowGraph _graph = graph ?? throw new ArgumentNullException(nameof(graph));

    public void Open(ValueEdge edge)
    {
        ArgumentNullException.ThrowIfNull(edge);
        Open(edge, 0);
    }

    private void Open(ValueEdge edge, int gate)
    {
        if (gate == edge.Gates.Length) _graph.Connect(edge.Source, edge.Target);
        else _graph.When(edge.Gates[gate], () => Open(edge, gate + 1));
    }
}
