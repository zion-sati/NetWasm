// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// Runs a rule on what a supporting rule wrote for it, and keeps the supporting rule's changes only with a change of the
// rule. A program is rebuilt until no reduction changes a body, and rebuilding can bring back what the supporting rule
// removed: a struct a call takes whole is split and put together again from its fields' locals, each a new local that
// holds a literal. A change that serves nothing would then repeat in every round, and the compile would not end.
internal sealed class SupportedRewriteRule(IMethodRewriteRule support, IMethodRewriteRule rule) : IMethodRewriteRule
{
    private readonly IMethodRewriteRule _support = support ?? throw new ArgumentNullException(nameof(support));
    private readonly IMethodRewriteRule _rule = rule ?? throw new ArgumentNullException(nameof(rule));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var supported = _support.Rewrite(body);
        var rewritten = _rule.Rewrite(supported);
        return ReferenceEquals(rewritten, supported) ? body : rewritten;
    }
}
