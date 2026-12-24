// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

internal interface IComparedValueRangesFactory
{
    // The compared ranges of one method, its body as the graph was built from it.
    IComparedValueRanges Create(CilMethodBody body, ValidatedControlFlowGraph graph);
}

internal sealed class ComparedValueRangesFactory(IIntegerRangeAnalysis analysis) : IComparedValueRangesFactory
{
    private readonly IIntegerRangeAnalysis _analysis = analysis ?? throw new ArgumentNullException(nameof(analysis));

    public IComparedValueRanges Create(CilMethodBody body, ValidatedControlFlowGraph graph)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(graph);
        return new LazyComparedValueRanges(body.Instructions, graph, _analysis);
    }
}
