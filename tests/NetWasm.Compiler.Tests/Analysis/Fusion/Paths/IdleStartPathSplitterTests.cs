// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Fusion.Paths;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion.Paths;

using static ObjectReplacementFixtures;

public sealed class IdleStartPathSplitterTests
{
    private static readonly CilMethodBody Code = Body(new CilBuilder().Return());
    private static readonly CilMethodBody Moved = Body(new CilBuilder().Op(CilOperation.Nop).Return());
    private static readonly CilMethodBody Split = Body(new CilBuilder().Op(CilOperation.Nop).Op(CilOperation.Nop).Return());

    [Fact]
    public void ABodyWithNoPathOnceTheStartIsOutIsSplitAsItIs() =>
        Assert.Same(Split, new IdleStartPathSplitter(new Paths(Code), new Starts(Moved)).Split(Code));

    [Fact]
    public void ThePathIsSplitOnceTheStartIsOut()
    {
        var paths = new Paths(Moved);

        Assert.Same(Split, new IdleStartPathSplitter(paths, new Starts(Moved)).Split(Code));
        Assert.Equal(1, paths.Asked);
    }

    [Fact]
    public void AStartThatMakesNoPathIsOutAllTheSame() =>
        Assert.Same(Moved, new IdleStartPathSplitter(new Paths(null), new Starts(Moved)).Split(Code));

    [Fact]
    public void ABodyWithoutSuchAStartIsAskedAboutOnce()
    {
        var paths = new Paths(null);

        Assert.Same(Code, new IdleStartPathSplitter(paths, new Starts(Code)).Split(Code));
        Assert.Equal(1, paths.Asked);
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new IdleStartPathSplitter(null!, new Starts(Code)));
        Assert.Throws<ArgumentNullException>(() => new IdleStartPathSplitter(new Paths(null), null!));
        Assert.Throws<ArgumentNullException>(() => new IdleStartPathSplitter(new Paths(null), new Starts(Code)).Split(null!));
    }

    // Splits one body.
    private sealed class Paths(CilMethodBody? splits) : IObjectPathSplitter
    {
        public int Asked { get; private set; }

        CilMethodBody IObjectPathSplitter.Split(CilMethodBody body)
        {
            Asked++;
            return ReferenceEquals(body, splits) ? Split : body;
        }
    }

    private sealed class Starts(CilMethodBody moved) : IMethodRewriteRule
    {
        public CilMethodBody Rewrite(CilMethodBody body) => moved;
    }
}
