// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading;

internal sealed class StateThreadedMethodReader(ISwitchCaseReader cases, IHandledLocalFinder handled, ICountingStoreFinder counting) : IStateThreadedMethodReader
{
    private readonly ISwitchCaseReader _cases = cases ?? throw new ArgumentNullException(nameof(cases));
    private readonly IHandledLocalFinder _handled = handled ?? throw new ArgumentNullException(nameof(handled));
    private readonly ICountingStoreFinder _counting = counting ?? throw new ArgumentNullException(nameof(counting));

    public StateThreadedMethod Read(ControlFlowGraph graph, ImmutableArray<int> locals)
    {
        ArgumentNullException.ThrowIfNull(graph);
        var instructions = graph.MethodBody.Instructions;
        var counting = _counting.Find(instructions);
        var counts = instructions.Any(instruction =>
            counting.Contains(instruction.Offset) && locals.Contains(((CilOperand.Index)instruction.Operand).Value));
        return new(graph, locals, _cases.Read(instructions))
        {
            Stored = counts ? [.. locals] : _handled.Find(graph.MethodBody).Intersect(locals),
            Counting = counting,
        };
    }
}
