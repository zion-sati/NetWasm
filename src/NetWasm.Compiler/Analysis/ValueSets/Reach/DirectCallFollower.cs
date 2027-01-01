// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.Reach;

// It runs its callee, whose parameters the block's edges feed. A method of a class only running code makes objects of runs once
// it has made one.
internal sealed class DirectCallFollower(IMembership<EntityKey> constructed, ValueFlowGraph graph, RunningCode code) : ICallFollower
{
    private readonly IMembership<EntityKey> _constructed = constructed ?? throw new ArgumentNullException(nameof(constructed));
    private readonly ValueFlowGraph _graph = graph ?? throw new ArgumentNullException(nameof(graph));
    private readonly RunningCode _code = code ?? throw new ArgumentNullException(nameof(code));

    public void Follow(ValueCall call)
    {
        ArgumentNullException.ThrowIfNull(call);
        var definition = call.Callee.Definition;
        if (definition.IsStatic || !_constructed.Contains(definition.DeclaringType)) _code.Reach(call.Callee);
        else _graph.When(ValueGate.Made(definition.DeclaringType), () => _code.Reach(call.Callee));
    }
}
