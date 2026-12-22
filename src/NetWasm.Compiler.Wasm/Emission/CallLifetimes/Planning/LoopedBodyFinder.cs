// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.CallLifetimes.Planning;

internal sealed class LoopedBodyFinder(
    IControlFlowGraphBuilder graphs,
    IControlFlowNaturalLoopAnalyzer loops) : ILoopedBodyFinder
{
    private readonly IControlFlowGraphBuilder _graphs =
        graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly IControlFlowNaturalLoopAnalyzer _loops =
        loops ?? throw new ArgumentNullException(nameof(loops));

    public LoopedBody? Find(StructuredMethodHeader header)
    {
        ArgumentNullException.ThrowIfNull(header);
        var graph = _graphs.Build(new CilMethodBody(
            header.Method, header.MaxStack, header.Locals, header.Instructions)
        {
            MethodInstance = header.MethodInstance,
            LocalSignatureTypes = header.LocalSignatureTypes,
        });
        var blocks = _loops.Analyze(graph, graph.Entry.Index, graph.ReachableBlocks)
            .SelectMany(loop => loop).ToImmutableHashSet();
        return blocks.IsEmpty ? null : new LoopedBody(graph, blocks);
    }
}
