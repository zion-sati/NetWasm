// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

// The loop invariant hoisters in turn: each moves values of its own kind ahead of the loops (memory reads, then
// branching computations, which may compute from the locals the reads were moved to).
internal sealed class LoopInvariantHoisters(params ILoopInvariantExpressionHoister[] hoisters) : ILoopInvariantExpressionHoister
{
    private readonly ImmutableArray<ILoopInvariantExpressionHoister> _hoisters = hoisters is null
        ? throw new ArgumentNullException(nameof(hoisters))
        : [.. hoisters];

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        foreach (var hoister in _hoisters) body = hoister.Rewrite(body);
        return body;
    }
}
