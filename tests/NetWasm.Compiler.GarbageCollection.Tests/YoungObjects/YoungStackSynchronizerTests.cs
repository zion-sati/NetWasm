// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection.YoungObjects;
using static NetWasm.Compiler.GarbageCollection.Tests.YoungObjects.YoungObjectFixtures;

namespace NetWasm.Compiler.GarbageCollection.Tests.YoungObjects;

// The followed stack forgotten at the depth the next instruction starts with, where there is a next instruction.
public sealed class YoungStackSynchronizerTests
{
    private readonly Resetter _resetter = new();

    [Fact]
    public void ForgetsTheStackAtTheNextInstructionsDepth()
    {
        var stack = Stack("YN");

        Assert.True(new YoungStackSynchronizer(_resetter).Synchronize(stack, Depth(3)));

        Assert.Equal([3], _resetter.Depths);
        Assert.Same(stack, _resetter.Stacks.Single());
    }

    [Fact]
    public void AtTheEndOfTheBlockThereIsNothingToForgetTo()
    {
        Assert.False(new YoungStackSynchronizer(_resetter).Synchronize(Stack("Y"), default));

        Assert.Empty(_resetter.Depths);
    }

    [Fact]
    public void RejectsMissingDependenciesAndInput()
    {
        Assert.Throws<ArgumentNullException>(() => new YoungStackSynchronizer(null!));
        Assert.Throws<ArgumentNullException>(() => new YoungStackSynchronizer(_resetter).Synchronize(null!, Depth(1)));
    }

    private sealed class Resetter : IYoungStackResetter
    {
        public List<int> Depths { get; } = [];

        public List<List<YoungValue>> Stacks { get; } = [];

        public void Reset(List<YoungValue> stack, int depth)
        {
            Depths.Add(depth);
            Stacks.Add(stack);
        }
    }
}
