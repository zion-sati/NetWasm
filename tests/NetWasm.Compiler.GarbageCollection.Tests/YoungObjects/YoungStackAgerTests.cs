// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.GarbageCollection.YoungObjects;
using static NetWasm.Compiler.GarbageCollection.Tests.YoungObjects.YoungObjectFixtures;

namespace NetWasm.Compiler.GarbageCollection.Tests.YoungObjects;

// What a collection does to the followed stack.
public sealed class YoungStackAgerTests
{
    private readonly YoungStackAger _ager = new();

    [Theory]
    [InlineData("YNOY", "ONOO")]
    [InlineData("NN", "NN")]
    [InlineData("OO", "OO")]
    [InlineData("", "")]
    public void EveryYoungObjectMovesOnAndNullStaysNull(string before, string after)
    {
        var stack = Stack(before);

        _ager.Age(stack);

        Assert.Equal(after, Letters(stack));
    }

    [Fact]
    public void RejectsAMissingStack() => Assert.Throws<ArgumentNullException>(() => _ager.Age(null!));
}
