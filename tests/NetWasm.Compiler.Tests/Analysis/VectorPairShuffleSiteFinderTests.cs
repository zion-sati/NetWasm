// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

using static ConstantVectorTestSupport;

// The PackedSimd.Shuffle calls of a body, whose indices are bytes.
public sealed class VectorPairShuffleSiteFinderTests
{
    private readonly VectorPairShuffleSiteFinder _finder = new(new IntrinsicCallReader(new Calls(), new Intrinsics()));

    [Fact]
    public void ConstructorAndMethodRejectMissingArguments()
    {
        Assert.Throws<ArgumentNullException>(() => new VectorPairShuffleSiteFinder(null!));
        Assert.Throws<ArgumentNullException>(() => _finder.Find(null!));
    }

    [Theory]
    [InlineData("i1")]
    [InlineData("u1")]
    public void ShufflesAreSitesOfByteLanesInInstructionOrder(string element)
    {
        var shuffle = Call(Packed("Shuffle", Lane(element), 3));

        Assert.Equal([new ShuffleSite(1, 1), new ShuffleSite(3, 1)], _finder.Find(Body([shuffle, Op(CilOperation.Nop), shuffle])));
    }

    // Another instruction, another PackedSimd method, and one that is no overload of PackedSimd.
    [Fact]
    public void NothingElseIsASite()
    {
        ImmutableArray<CilInstruction> others =
        [
            Op(CilOperation.Nop), Call(Shuffle(Lane("u1"))), Call(Packed("Swizzle", Lane("u1"), 2)), Call(Packed("Shuffle", Lane("i4"), 3)),
        ];

        Assert.Empty(_finder.Find(Body([.. others])));
    }
}
