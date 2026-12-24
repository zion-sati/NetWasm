// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.GarbageCollection.YoungObjects;
using static NetWasm.Compiler.GarbageCollection.Tests.YoungObjects.YoungObjectFixtures;

namespace NetWasm.Compiler.GarbageCollection.Tests.YoungObjects;

// The followed stack started again at a depth, knowing nothing.
public sealed class YoungStackResetterTests
{
    private readonly YoungStackResetter _resetter = new();

    [Theory]
    [InlineData("YNO", 2, "OO")]
    [InlineData("Y", 4, "OOOO")]
    [InlineData("YN", 0, "")]
    [InlineData("", 1, "O")]
    public void TheStackStartsAgainAtTheDepthKnowingNothing(string before, int depth, string after)
    {
        var stack = Stack(before);

        _resetter.Reset(stack, depth);

        Assert.Equal(after, Letters(stack));
    }

    [Fact]
    public void RejectsAMissingStack() => Assert.Throws<ArgumentNullException>(() => _resetter.Reset(null!, 1));
}
