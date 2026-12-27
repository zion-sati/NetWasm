// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

public sealed class FusedBodyFinisherTests
{
    private static CilMethodBody Body(int length)
    {
        var code = new IntegerCode();
        for (var index = 2; index < length; index++) code.Op(CilOperation.Nop);
        return code.Ld(1).Op(CilOperation.Return).Body();
    }

    // The rules that give the longer body are preferred, and give way where it does not fit.
    [Theory]
    [InlineData(10, 9)]
    [InlineData(8, 5)]
    [InlineData(4, null)]
    public void TheFirstBodyThatFitsIsTaken(int room, int? length)
    {
        var unfused = Body(3);
        var sizes = new Sizes(room);
        var finisher = new FusedBodyFinisher([new Gives(Body(9)), new Gives(Body(5))], sizes);

        Assert.Equal(length, finisher.Finish(Body(6), 70, unfused)?.Instructions.Length);
        Assert.Equal((70, unfused), sizes.Asked);
    }

    // The second rules cost nothing where the first will do.
    [Fact]
    public void NoOtherRulesRunOnceOneFits()
    {
        var other = new Gives(Body(5));

        new FusedBodyFinisher([new Gives(Body(9)), other], new Sizes(10)).Finish(Body(6), 70, Body(3));

        Assert.Equal(0, other.Runs);
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new FusedBodyFinisher(null!, new Sizes(1)));
        Assert.Throws<ArgumentNullException>(() => new FusedBodyFinisher([], null!));
        var finisher = new FusedBodyFinisher([], new Sizes(1));
        Assert.Throws<ArgumentNullException>(() => finisher.Finish(null!, 0, Body(3)));
        Assert.Throws<ArgumentNullException>(() => finisher.Finish(Body(3), 0, null!));
    }

    private sealed class Gives(CilMethodBody result) : IMethodSpecializer
    {
        public int Runs { get; private set; }

        public CilMethodBody Rewrite(CilMethodBody body)
        {
            Runs++;
            return result;
        }
    }

    private sealed class Sizes(int room) : IFusionSizeDecider
    {
        public (int, CilMethodBody)? Asked { get; private set; }

        public bool Fits(int broughtIn, CilMethodBody unfused, CilMethodBody finished)
        {
            Asked = (broughtIn, unfused);
            return finished.Instructions.Length <= room;
        }
    }
}
