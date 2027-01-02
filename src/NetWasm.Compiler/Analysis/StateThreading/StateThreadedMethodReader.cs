// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading;

internal sealed class StateThreadedMethodReader(IHandledLocalFinder handled) : IStateThreadedMethodReader
{
    private readonly IHandledLocalFinder _handled = handled ?? throw new ArgumentNullException(nameof(handled));

    public StateThreadedMethod Read(ThreadableCode code, ImmutableArray<int> locals)
    {
        ArgumentNullException.ThrowIfNull(code);
        var body = code.Graph.MethodBody;
        var counts = body.Instructions.Any(instruction =>
            code.Counting.Contains(instruction.Offset) && locals.Contains(((CilOperand.Index)instruction.Operand).Value));
        return new(code.Graph, locals, code.Cases)
        {
            Stored = counts ? [.. locals] : _handled.Find(body).Intersect(locals),
            Counting = code.Counting,
        };
    }
}
