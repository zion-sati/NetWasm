// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.Analysis.StateThreading;

internal sealed class LostStateFinder(IHandlerCodeReader handlers) : ILostStateFinder
{
    private readonly IHandlerCodeReader _handlers = handlers ?? throw new ArgumentNullException(nameof(handlers));

    public ImmutableArray<bool> Find(StateThreadedMethod method)
    {
        ArgumentNullException.ThrowIfNull(method);
        var (graph, _, _) = method;
        if (method.Handled.IsEmpty) return [.. graph.Blocks.Select(static _ => false)];
        var inside = _handlers.Read(graph.MethodBody, graph.Blocks.Select(static block => block.StartOffset));
        return [.. graph.Blocks.Select(block => inside[block.Index] || !graph.FinallySuccessors[block.Index].IsEmpty)];
    }
}
