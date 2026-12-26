// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.Reach;

internal sealed class BlockOpener(
    IFieldOpener fields,
    IEdgeOpener edges,
    IClassConstructorStarter classConstructors,
    IMadeTypeRecorder made,
    IReadOnlyDictionary<ValueCallKind, ICallFollower> calls,
    IBranchFollower branches,
    RunningCode code) : IBlockOpener
{
    private readonly IFieldOpener _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IEdgeOpener _edges = edges ?? throw new ArgumentNullException(nameof(edges));
    private readonly IClassConstructorStarter _classConstructors = classConstructors ?? throw new ArgumentNullException(nameof(classConstructors));
    private readonly IMadeTypeRecorder _made = made ?? throw new ArgumentNullException(nameof(made));
    private readonly IReadOnlyDictionary<ValueCallKind, ICallFollower> _calls = calls ?? throw new ArgumentNullException(nameof(calls));
    private readonly IBranchFollower _branches = branches ?? throw new ArgumentNullException(nameof(branches));
    private readonly RunningCode _code = code ?? throw new ArgumentNullException(nameof(code));

    public void Open(ValueFlowMethod method, int block)
    {
        ArgumentNullException.ThrowIfNull(method);
        var added = method.Summary.Blocks[block];
        foreach (var field in added.Fields) _fields.Open(field);
        foreach (var edge in added.Edges) _edges.Open(edge);
        foreach (var type in added.StaticTypes) _classConstructors.Start(type);
        foreach (var type in added.Constructed) _made.Record(type);
        foreach (var call in added.Calls) _calls[call.Kind].Follow(call);
        // An exception anywhere in the block starts its handlers. A leave runs the finally blocks it exits, the only way into one
        // whose try cannot throw.
        var graph = method.Body.ControlFlow.Graph;
        foreach (var handler in graph.ExceptionalSuccessors[block]) _code.Start(method, handler);
        foreach (var next in graph.FinallySuccessors[block]) _code.Start(method, next);
        // A filter ends by choosing whether its handler, the code after it, runs.
        if (graph.Blocks[block].Terminator is { Operation: CilOperation.EndFilter, NextOffset: var filtered })
            _code.Start(method, graph.GetBlockAtOffset(filtered).Index);
        _branches.Follow(method, block);
    }
}
