// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.StateThreading.Counters;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.StateThreading.Counters;

public sealed class CountedStateRulesTests
{
    private static readonly CilMethodBody Body = new IntegerCode().Ld(1).Op(CilOperation.Return).Zeroed();

    [Fact]
    public void EachRuleGetsWhatTheOneBeforeItLeft()
    {
        var first = new Adding(3);
        var second = new Adding(5);

        var rewritten = new CountedStateRules(new Told(true), [first, second]).Rewrite(Body);

        Assert.Same(Body, first.Given);
        Assert.Equal(Body.MaxStack + 3, second.Given!.MaxStack);
        Assert.Equal(Body.MaxStack + 8, rewritten.MaxStack);
    }

    [Fact]
    public void NoRuleRunsWithoutACountedState()
    {
        var rule = new Adding(3);

        Assert.Same(Body, new CountedStateRules(new Told(false), [rule]).Rewrite(Body));
        Assert.Null(rule.Given);
    }

    [Fact]
    public void RejectsAMissingBody() =>
        Assert.Throws<ArgumentNullException>("body", () => new CountedStateRules(new Told(true), []).Rewrite(null!));

    private sealed class Told(bool counted) : ICountedStateDetector
    {
        public bool Detect(CilMethodBody body) => counted;
    }

    private sealed class Adding(int slots) : IMethodRewriteRule
    {
        public CilMethodBody? Given { get; private set; }

        public CilMethodBody Rewrite(CilMethodBody body)
        {
            Given = body;
            return body with { MaxStack = body.MaxStack + slots };
        }
    }
}
