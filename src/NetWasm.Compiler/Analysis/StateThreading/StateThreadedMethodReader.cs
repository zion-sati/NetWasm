// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.StateThreading;

internal sealed class StateThreadedMethodReader(ISwitchCaseReader cases, IHandledLocalFinder handled) : IStateThreadedMethodReader
{
    private readonly ISwitchCaseReader _cases = cases ?? throw new ArgumentNullException(nameof(cases));
    private readonly IHandledLocalFinder _handled = handled ?? throw new ArgumentNullException(nameof(handled));

    public StateThreadedMethod Read(ControlFlowGraph graph, ImmutableArray<int> locals)
    {
        ArgumentNullException.ThrowIfNull(graph);
        return new(graph, locals, _cases.Read(graph.MethodBody.Instructions)) { Handled = _handled.Find(graph.MethodBody).Intersect(locals) };
    }
}
