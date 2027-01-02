// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.StateThreading;

internal sealed class ThreadableCodeReader(ISwitchCaseReader cases, ICountingStoreFinder counting) : IThreadableCodeReader
{
    private readonly ISwitchCaseReader _cases = cases ?? throw new ArgumentNullException(nameof(cases));
    private readonly ICountingStoreFinder _counting = counting ?? throw new ArgumentNullException(nameof(counting));

    public ThreadableCode Read(ControlFlowGraph graph)
    {
        ArgumentNullException.ThrowIfNull(graph);
        var instructions = graph.MethodBody.Instructions;
        return new(graph, _cases.Read(instructions), _counting.Find(instructions));
    }
}
