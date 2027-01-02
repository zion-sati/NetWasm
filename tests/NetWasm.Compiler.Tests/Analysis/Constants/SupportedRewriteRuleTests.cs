// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

// The rules change the stack depth: the support adds one, the rule triples a depth it accepts.
public sealed class SupportedRewriteRuleTests
{
    private static readonly CilMethodBody Body = new IntegerCode().Ld(0).Op(CilOperation.Return).Body() with { MaxStack = 8 };

    [Fact]
    public void TheRuleChangesWhatTheSupportWrote() => Assert.Equal((8 + 1) * 3, Rule(supported: 9).Rewrite(Body).MaxStack);

    [Fact]
    public void WhatTheSupportWroteGoesWhereTheRuleChangesNothing() => Assert.Same(Body, Rule(supported: 8).Rewrite(Body));

    [Fact]
    public void ABodyTheSupportLeavesIsTheRules()
    {
        Assert.Equal(8 * 3, new SupportedRewriteRule(new Depth(static _ => null), new Depth(static depth => depth * 3)).Rewrite(Body).MaxStack);
        Assert.Same(Body, new SupportedRewriteRule(new Depth(static _ => null), new Depth(static _ => null)).Rewrite(Body));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new SupportedRewriteRule(null!, new Depth(static _ => null)));
        Assert.Throws<ArgumentNullException>(() => new SupportedRewriteRule(new Depth(static _ => null), null!));
        Assert.Throws<ArgumentNullException>(() => Rule(supported: 9).Rewrite(null!));
    }

    private static SupportedRewriteRule Rule(int supported) =>
        new(new Depth(static depth => depth + 1), new Depth(depth => depth == supported ? depth * 3 : null));

    private sealed class Depth(Func<int, int?> change) : IMethodRewriteRule
    {
        public CilMethodBody Rewrite(CilMethodBody body) => change(body.MaxStack) is { } depth ? body with { MaxStack = depth } : body;
    }
}
