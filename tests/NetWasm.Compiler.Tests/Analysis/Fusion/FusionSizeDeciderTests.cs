// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

using static ObjectReplacementFixtures;

public sealed class FusionSizeDeciderTests
{
    private static CilMethodBody Code(int instructions, int nops = 0)
    {
        var code = new CilBuilder();
        for (var index = 0; index < nops; index++) code.Op(CilOperation.Nop);
        for (var index = 1; index < instructions; index++) code.Op(CilOperation.LoadNull);
        return Body(code.Return());
    }

    [Theory]
    [InlineData(10, 100, true)]
    [InlineData(11, 15, true)]
    [InlineData(11, 16, false)]
    [InlineData(200, 5, true)]
    public void AFusionFitsByWhatItBroughtInOrByWhatTheBodyGrewBy(int broughtIn, int fused, bool fits) =>
        Assert.Equal(fits, new FusionSizeDecider(10).Fits(broughtIn, Code(5), Code(fused)));

    [Fact]
    public void WhatEmitsNothingIsNotCounted()
    {
        Assert.True(new FusionSizeDecider(10).Fits(11, Code(5), Code(15, nops: 20)));
        Assert.False(new FusionSizeDecider(10).Fits(11, Code(5, nops: 20), Code(16)));
    }

    [Fact]
    public void BothBodiesAreRequired()
    {
        var decider = new FusionSizeDecider(10);

        Assert.Throws<ArgumentNullException>(() => decider.Fits(1, null!, Code(1)));
        Assert.Throws<ArgumentNullException>(() => decider.Fits(1, Code(1), null!));
    }
}
