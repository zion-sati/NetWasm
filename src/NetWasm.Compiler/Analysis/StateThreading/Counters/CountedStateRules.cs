// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading.Counters;

// Runs its rules where a state counts: they go over the whole method, and no other body gains by them.
internal sealed class CountedStateRules(ICountedStateDetector states, IEnumerable<IMethodRewriteRule> rules) : IMethodRewriteRule
{
    private readonly ICountedStateDetector _states = states ?? throw new ArgumentNullException(nameof(states));
    private readonly ImmutableArray<IMethodRewriteRule> _rules = [.. rules ?? throw new ArgumentNullException(nameof(rules))];

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        return _states.Detect(body) ? _rules.Aggregate(body, static (current, rule) => rule.Rewrite(current)) : body;
    }
}
