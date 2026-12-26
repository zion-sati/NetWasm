// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.BlockLayout;

// The body with its blocks in the planned order. Inlining and state threading leave a method's code in the pieces it came
// from, joined by jumps. A protected region has to stay in one piece, so a body with one keeps its order, as does an
// irreducible one and one whose proofs name instructions by their offsets.
internal sealed class BlockLayoutRewriter(
    IControlFlowGraphBuilder graphs, IBlockOrderPlanner orders, IOrderedBlockWriter writer) : IMethodRewriteRule
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly IBlockOrderPlanner _orders = orders ?? throw new ArgumentNullException(nameof(orders));
    private readonly IOrderedBlockWriter _writer = writer ?? throw new ArgumentNullException(nameof(writer));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!body.ExceptionRegions.IsEmpty || body.ArrayBoundsProof is not null || body.IntegerCheckProof is not null) return body;
        var graph = _graphs.Build(body);
        return _orders.Plan(graph) is { } order ? _writer.Write(graph, order) : body;
    }
}
