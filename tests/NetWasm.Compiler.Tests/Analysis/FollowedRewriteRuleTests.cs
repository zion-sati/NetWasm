// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

public sealed class FollowedRewriteRuleTests
{
    private static readonly CilMethodBody Body = new IntegerCode().Ld(0).Op(CilOperation.Return).Body();

    [Fact]
    public void TheNextRuleRunsOnWhatTheFirstRewrote() =>
        Assert.Equal((Body.MaxStack + 1) * 3,
            new FollowedRewriteRule(new Stack(static depth => depth + 1), new Stack(static depth => depth * 3)).Rewrite(Body).MaxStack);

    [Fact]
    public void AMethodTheFirstLeavesIsNotTheNextOnes() =>
        Assert.Same(Body, new FollowedRewriteRule(new MethodRewriteSequence([]), new Stack(static depth => depth * 3)).Rewrite(Body));

    [Fact]
    public void ABodyIsRequired() =>
        Assert.Throws<ArgumentNullException>("body", () => new FollowedRewriteRule(new MethodRewriteSequence([]), new MethodRewriteSequence([])).Rewrite(null!));

    private sealed class Stack(Func<int, int> depth) : IMethodRewriteRule
    {
        public CilMethodBody Rewrite(CilMethodBody body) => body with { MaxStack = depth(body.MaxStack) };
    }
}
