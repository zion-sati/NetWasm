// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

// The loop invariant rules in turn: the copies a loop makes of slots it doesn't change are read as those slots, so that
// a read through one is a read the loop doesn't change; then each hoister moves values of its own kind ahead of the
// loops (memory reads, then branching computations, which may compute from the locals the reads were moved to).
internal sealed class LoopInvariantHoisters(params IMethodRewriteRule[] rules) : ILoopInvariantExpressionHoister
{
    private readonly ImmutableArray<IMethodRewriteRule> _rules = rules is null
        ? throw new ArgumentNullException(nameof(rules))
        : [.. rules];

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        foreach (var rule in _rules) body = rule.Rewrite(body);
        return body;
    }
}
