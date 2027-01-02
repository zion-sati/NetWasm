// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

public sealed class MethodRewriteSequenceTests
{
    [Fact]
    public void EachRuleRunsOnceOnWhatTheOneBeforeItLeft()
    {
        var body = new IntegerCode().Ld(0).Op(CilOperation.Return).Body();

        Assert.Equal(8 * 3 + 1, new MethodRewriteSequence([new Stack(static depth => depth * 3), new Stack(static depth => depth + 1)]).Rewrite(body).MaxStack);
        Assert.Same(body, new MethodRewriteSequence([]).Rewrite(body));
        Assert.Throws<ArgumentNullException>(() => new MethodRewriteSequence(null!));
        Assert.Throws<ArgumentNullException>(() => new MethodRewriteSequence([]).Rewrite(null!));
    }

    private sealed class Stack(Func<int, int> depth) : IMethodRewriteRule
    {
        public CilMethodBody Rewrite(CilMethodBody body) => body with { MaxStack = depth(body.MaxStack) };
    }
}
