// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Allocations;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Allocations;

using static UnusedAllocationFixtures;

// Where the pop of a push is, and how much the push took, over a fake of what may be dropped. Which pushes have a pop is
// tested with what is done to them (UnusedPushRewriterTests).
public sealed class DroppedPushFinderTests
{
    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>(() => new DroppedPushFinder(null!));
        Assert.Throws<ArgumentNullException>(() => new DroppedPushFinder(new Takes(0)).Find(null!, new HashSet<int>(), 0));
        Assert.Throws<ArgumentNullException>(() => new DroppedPushFinder(new Takes(0)).Find([], null!, 0));
    }

    [Fact]
    public void ThePopAndWhatThePushTookAreFound()
    {
        var instructions = Body(I(CilOperation.LoadNull), I(CilOperation.NewObject), I(CilOperation.Nop), I(CilOperation.Pop)).Instructions;

        Assert.Equal(new DroppedPush(3, 4), new DroppedPushFinder(new Takes(4)).Find(instructions, new HashSet<int> { 0, 1 }, 1));
        Assert.Null(new DroppedPushFinder(new Takes(4)).Find(instructions, new HashSet<int> { 3 }, 1));
        Assert.Null(new DroppedPushFinder(new Takes(null)).Find(instructions, new HashSet<int>(), 1));
    }

    private sealed class Takes(int? values) : IDroppedValueClassifier
    {
        public int? Classify(CilInstruction instruction) => values;
    }
}
