// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Fusion.Guards;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Fusion.Guards;

public sealed class ClassTestChoicesTests
{
    private readonly ClassTestChoices _choices = new();

    // The method analysis records a call again in every closure build, which takes nothing back.
    [Fact]
    public void ARecordedCallIsChosenOnce()
    {
        Assert.False(_choices.Choose("Run", 3));
        _choices.Record("Run", 3);
        Assert.False(Has("Run", 3));

        Assert.True(_choices.Choose("Run", 3));
        Assert.True(Has("Run", 3));

        _choices.Record("Run", 3);
        Assert.False(_choices.Choose("Run", 3));
        Assert.True(Has("Run", 3));
    }

    [Fact]
    public void ACallIsOneOfItsMethod()
    {
        _choices.Record("Run", 3);
        _choices.Choose("Run", 3);

        Assert.False(Has("Run", 4));
        Assert.False(Has("Other", 3));
    }

    [Fact]
    public void AMethodIsRequired()
    {
        Assert.Throws<ArgumentNullException>("method", () => _choices.Record(null!, 1));
        Assert.Throws<ArgumentNullException>("method", () => _choices.Choose(null!, 1));
    }

    private bool Has(string method, long callSite) => _choices.Contains((method, callSite));
}
