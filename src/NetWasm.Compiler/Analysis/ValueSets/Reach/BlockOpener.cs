// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.Reach;

// The code after an instruction that may never end runs only once it can (VALUE_SET_REACHABILITY_DESIGN.md, 4.10). That it can
// is found like every other value, from nothing: a method that only calls itself never ends, and neither does its caller.
internal sealed class BlockOpener(IBlockPartOpener parts, IBranchFollower branches, ValueFlowGraph values, RunningCode code) : IBlockOpener
{
    private readonly IBlockPartOpener _parts = parts ?? throw new ArgumentNullException(nameof(parts));
    private readonly IBranchFollower _branches = branches ?? throw new ArgumentNullException(nameof(branches));
    private readonly ValueFlowGraph _values = values ?? throw new ArgumentNullException(nameof(values));
    private readonly RunningCode _code = code ?? throw new ArgumentNullException(nameof(code));

    public void Open(ValueFlowMethod method, int block, int part)
    {
        ArgumentNullException.ThrowIfNull(method);
        var graph = method.Body.ControlFlow.Graph;
        // An exception anywhere in the block starts its handlers, that of a call that never ends too.
        if (part == 0) foreach (var handler in graph.ExceptionalSuccessors[block]) _code.Start(method, handler);
        var added = method.Summary.Blocks[block].Parts[part];
        _parts.Open(added);
        if (added.Ending is { } ending)
        {
            method.Waiting[block] = ending;
            _values.When(ending.Gate, () =>
            {
                method.Waiting[block] = null;
                _code.Continue(method, block, part + 1);
            });
            return;
        }
        // A leave runs the finally blocks it exits, the only way into one whose try cannot throw.
        foreach (var next in graph.FinallySuccessors[block]) _code.Start(method, next);
        // A filter ends by choosing whether its handler, the code after it, runs.
        if (graph.Blocks[block].Terminator is { Operation: CilOperation.EndFilter, NextOffset: var filtered })
            _code.Start(method, graph.GetBlockAtOffset(filtered).Index);
        _branches.Follow(method, block);
    }
}
