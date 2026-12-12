// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// Applies a rule whose rewrites decide branches (calls whose constant arguments determine their result, or a
// known-argument copy's tests of its values), then, only where the rule changed the body, removes the branches and code
// those results decide.
internal sealed class ConstantCallFoldingRule(
    IMethodRewriteRule calls,
    IMethodSpecializer cleanup) : IMethodRewriteRule
{
    private readonly IMethodRewriteRule _calls = calls ?? throw new ArgumentNullException(nameof(calls));
    private readonly IMethodSpecializer _cleanup = cleanup ?? throw new ArgumentNullException(nameof(cleanup));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var folded = _calls.Rewrite(body);
        return ReferenceEquals(folded, body) ? body : _cleanup.Rewrite(folded);
    }
}
