// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.Reach;

// The methods reached and the blocks that can run, each once, and those whose turn has not come.
internal sealed class RunningCode
{
    private readonly HashSet<string> _known = new(StringComparer.Ordinal);
    private readonly List<ValueFlowMethod> _methods = [];
    private readonly Queue<MethodInstanceModel> _reached = new();
    private readonly Queue<(ValueFlowMethod Method, int Block, int Part)> _running = new();

    // The methods with a body that run.
    internal IReadOnlyCollection<ValueFlowMethod> Methods => _methods;

    internal bool IsSettled => _reached.Count == 0 && _running.Count == 0;

    internal void Reach(MethodInstanceModel method)
    {
        if (_known.Add(method.CanonicalName)) _reached.Enqueue(method);
    }

    internal void Enter(ValueFlowMethod method)
    {
        _methods.Add(method);
        Start(method, 0);
    }

    internal void Start(ValueFlowMethod method, int block)
    {
        if (method.Runs[block]) return;
        method.Runs[block] = true;
        Continue(method, block, 0);
    }

    // One of the block's parts runs.
    internal void Continue(ValueFlowMethod method, int block, int part) => _running.Enqueue((method, block, part));

    internal bool TryTakeMethod([MaybeNullWhen(false)] out MethodInstanceModel method) => _reached.TryDequeue(out method);

    internal bool TryTakeBlock(out (ValueFlowMethod Method, int Block, int Part) block) => _running.TryDequeue(out block);
}
