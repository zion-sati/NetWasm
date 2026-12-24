// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.EntryInitialization;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.EntryInitialization.EntryInitializationFixture;

namespace NetWasm.Compiler.Tests.Analysis.EntryInitialization;

public sealed class DepthFirstWalkerTests
{
    // 0 branches to 2 or falls to 1, which falls to 2; 2 branches back to 1 or falls to 3, which returns.
    [Fact]
    public void AnEdgeToABlockOnTheWalksPathRetreatsAndBlocksFinishAfterTheirSuccessors()
    {
        var walk = new DepthFirstWalker().Walk(Graph(
            Branch(CilOperation.BranchIfTrue, 2), Op(CilOperation.Nop), Op(CilOperation.Nop), Branch(CilOperation.BranchIfTrue, 1), Op(CilOperation.Return)));

        // A branch's target is walked before the block after it: 2, then 1, whose edge to 2 goes back.
        Assert.Equal((1, 2), Assert.Single(walk.Retreating));
        Assert.Equal([1, 3, 2, 0], walk.Postorder);
    }

    [Fact]
    public void ABlockTwoPathsMeetInFinishesOnce()
    {
        var walk = new DepthFirstWalker().Walk(Graph(Branch(CilOperation.BranchIfTrue, 2), Op(CilOperation.Nop), Op(CilOperation.Return)));

        Assert.Empty(walk.Retreating);
        Assert.Equal([2, 1, 0], walk.Postorder);
    }

    [Fact]
    public void AGraphIsRequired() => Assert.Throws<ArgumentNullException>("graph", () => new DepthFirstWalker().Walk(null!));
}
