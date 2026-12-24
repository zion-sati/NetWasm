// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structuring.Branching;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.Structuring.Branching.BranchingGraphs;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring.Branching;

// The if a block becomes, and its claim on the block's body.
public sealed class ConditionalDraftBuilderTests
{
    [Fact]
    public void OnlyTheFirstIfOfABlockIsItsOriginal()
    {
        var state = State(Chain());
        var block = state.Graph.Entry;
        var (whenTrue, whenFalse) = (new StructuredSequenceDraft([]), new StructuredSequenceDraft([]));
        var builder = new ConditionalDraftBuilder();

        var first = builder.Build(state, block, whenTrue, whenFalse);
        var second = builder.Build(state, block, whenTrue, whenFalse);

        Assert.Equal((true, false), (first.IsOriginal, second.IsOriginal));
        Assert.Same(block, first.ConditionBlock);
        Assert.Same(whenTrue, first.WhenTrue);
        Assert.Same(whenFalse, first.WhenFalse);
        Assert.Contains(block.Index, state.ClaimedBlockBodies);
        Assert.DoesNotContain(block.Index, state.BoundaryClaimedBlockBodies);
    }

    [Fact]
    public void ABoundarysBlockIsClaimedForTheBoundaryToo()
    {
        var state = State(Chain());
        state.BoundaryOwnedBlocks.Add(state.Graph.Entry.Index);

        new ConditionalDraftBuilder().Build(state, state.Graph.Entry, StructuredSequenceDraft.Empty, StructuredSequenceDraft.Empty);

        Assert.Contains(state.Graph.Entry.Index, state.BoundaryClaimedBlockBodies);
    }
}
