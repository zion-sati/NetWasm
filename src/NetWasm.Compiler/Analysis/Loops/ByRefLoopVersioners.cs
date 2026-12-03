// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

// The by-reference loop versioners in turn: each versions the loops of its own shape (indexed reads, counted walks). A
// loop twin's loops stay as they are.
internal sealed class ByRefLoopVersioners(params IByRefLoopVersioner[] versioners) : IByRefLoopVersioner
{
    private readonly ImmutableArray<IByRefLoopVersioner> _versioners = versioners is null
        ? throw new ArgumentNullException(nameof(versioners))
        : [.. versioners];

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        // A loop twin is the method's body without the copies: it runs where a test found a read could be at 0.
        if (body.Method.LoopTwinOf is not null) return body;
        foreach (var versioner in _versioners) body = versioner.Rewrite(body);
        return body;
    }
}
