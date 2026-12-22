// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.Structuring.ExceptionGroups.ExceptionGroupFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring.ExceptionGroups;

// Straight-line code that ends in a return.
public sealed class ReturnContinuationClassifierTests
{
    // Block 9 returns; -1 is a region that is no block.
    [Theory]
    [InlineData(new[] { 8, 9 }, true)]
    [InlineData(new[] { 9 }, true)]
    [InlineData(new[] { 9, 8 }, false)]
    [InlineData(new[] { -1, 9 }, false)]
    [InlineData(new[] { 9, -1 }, false)]
    [InlineData(new int[0], false)]
    public void OnlyBlocksThatEndInAReturnAre(int[] regions, bool returns)
    {
        var graph = State().Graph;

        Assert.Equal(returns, new ReturnContinuationClassifier().Classify(new([.. regions.Select(StructuredRegionDraft (block) =>
            block < 0 ? new StructuredLoopBreakDraft() : new StructuredBlockDraft(graph.GetBlock(block)))])));
    }
}
