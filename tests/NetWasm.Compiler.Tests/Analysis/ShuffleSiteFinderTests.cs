// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

using static ConstantVectorTestSupport;

// The Shuffle calls of a body, each with the size in bytes of its indices' lanes.
public sealed class ShuffleSiteFinderTests
{
    private readonly ShuffleSiteFinder _finder = new(new IntrinsicCallReader(new Calls(), new Intrinsics()));

    [Fact]
    public void ConstructorAndMethodRejectMissingArguments()
    {
        Assert.Throws<ArgumentNullException>(() => new ShuffleSiteFinder(null!));
        Assert.Throws<ArgumentNullException>(() => _finder.Find(null!));
    }

    [Fact]
    public void ABodyWithNoCallHasNoSites() => Assert.Empty(_finder.Find(Body([Op(CilOperation.Nop)])));

    [Theory]
    [InlineData("i4", 4)]
    [InlineData("u2", 2)]
    [InlineData("u1", 1)]
    [InlineData("i8", 8)]
    public void AShuffleIsASiteWithItsIndicesLaneSize(string element, int laneSize) =>
        Assert.Equal([new ShuffleSite(1, laneSize)], _finder.Find(Body([Call(Shuffle(Lane(element)))])));

    [Fact]
    public void ShufflesAreSitesInInstructionOrder() =>
        Assert.Equal(
            [new ShuffleSite(1, 4), new ShuffleSite(3, 2)],
            _finder.Find(Body([Call(Shuffle(Lane("i4"))), Op(CilOperation.Nop), Call(Shuffle(Lane("u2")))])));

    [Fact]
    public void IndicesOfNativeSizedIntegersAreNoSite() =>
        Assert.Empty(_finder.Find(Body([Call(Shuffle(Lane("nativeint")))])));

    [Fact]
    public void AnotherCallIsNoSite() =>
        Assert.Empty(_finder.Find(Body([Call(Shuffle(Lane("i4"), token: 0x06000099))])));
}
