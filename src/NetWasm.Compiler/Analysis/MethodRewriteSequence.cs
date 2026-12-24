// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// Rules that run as one, each once, on what the rule before it left.
internal sealed class MethodRewriteSequence(IEnumerable<IMethodRewriteRule> rules) : IMethodRewriteRule
{
    private readonly ImmutableArray<IMethodRewriteRule> _rules = [.. rules ?? throw new ArgumentNullException(nameof(rules))];

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        return _rules.Aggregate(body, static (rewritten, rule) => rule.Rewrite(rewritten));
    }
}
