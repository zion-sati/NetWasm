// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

public sealed class UnsignedLoopRuleTests
{
    private static readonly CilMethodBody Body = new IntegerCode().Ld(0).Op(CilOperation.Return).Body();

    [Fact]
    public void OnlyAMethodWithSuchALoopIsRewritten()
    {
        var rewritten = Body with { MaxStack = 9 };

        Assert.Same(rewritten, new UnsignedLoopRule(new Tests(3), new Fixed(rewritten)).Rewrite(Body));
        Assert.Same(Body, new UnsignedLoopRule(new Tests(), new Fixed(rewritten)).Rewrite(Body));
    }

    private sealed class Tests(params int[] offsets) : IUnsignedLoopTestFinder
    {
        public IReadOnlySet<int> Find(CilMethodBody body) => offsets.ToHashSet();
    }

    private sealed class Fixed(CilMethodBody rewritten) : IMethodRewriteRule
    {
        public CilMethodBody Rewrite(CilMethodBody body) => rewritten;
    }
}
