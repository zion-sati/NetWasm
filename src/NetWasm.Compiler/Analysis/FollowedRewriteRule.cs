// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// Runs a rule for what another one leaves, and only on a method that one rewrote.
internal sealed class FollowedRewriteRule(IMethodRewriteRule first, IMethodRewriteRule next) : IMethodRewriteRule
{
    private readonly IMethodRewriteRule _first = first ?? throw new ArgumentNullException(nameof(first));
    private readonly IMethodRewriteRule _next = next ?? throw new ArgumentNullException(nameof(next));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var rewritten = _first.Rewrite(body);
        return ReferenceEquals(rewritten, body) ? body : _next.Rewrite(rewritten);
    }
}
