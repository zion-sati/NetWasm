// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.ControlFlow.Structuring.DispatcherLabels;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring.DispatcherLabels;

using static ControlFlowTestSupport;

public sealed class SequenceBlockFinderTests
{
    [Theory]
    [InlineData("a block", new[] { 6 })]
    [InlineData("an if", new[] { 3, 6 })]
    [InlineData("a loop", new[] { 3, 6 })]
    [InlineData("a loop without a condition", new[] { 6 })]
    [InlineData("a loop that tests last", new[] { 3, 6 })]
    [InlineData("a labeled block", new[] { 6 })]
    [InlineData("a switch", new[] { 0, 2, 3 })]
    [InlineData("a dispatcher", new[] { 0, 2, 3, 5, 6 })]
    [InlineData("a branch", new int[0])]
    public void EveryBlockWhoseCodeTheSequenceHoldsIsFound(string kind, int[] offsets)
    {
        var sequence = new StructuredSequenceDraft([Region(kind)]);
        var finder = new SequenceBlockFinder();

        Assert.Equal(offsets.Select(LoopWithExits.At), finder.Find(sequence).Order());
        Assert.Equal(offsets.Select(LoopWithExits.At), finder.Find(new([sequence, new StructuredLoopBreakDraft()])).Order());
    }

    private static StructuredRegionDraft Region(string kind)
    {
        var condition = LoopWithExits.Block(3).Block;
        var body = new StructuredSequenceDraft([LoopWithExits.Block(6)]);
        var none = StructuredSequenceDraft.Empty;
        return kind switch
        {
            "a block" => LoopWithExits.Block(6),
            "an if" => new StructuredIfDraft(condition, none, body),
            "a loop" => new StructuredLoopDraft(condition, true, body, none, none),
            "a loop without a condition" => new StructuredLoopDraft(null, true, body, none, none),
            "a loop that tests last" => new StructuredPostTestLoopDraft(body, condition, true, none, none),
            "a labeled block" => new StructuredLabeledBlockDraft(3, body),
            "a switch" => new StructuredSwitchDraft(condition, [LoopWithExits.Block(0).Block, LoopWithExits.Block(2).Block], [], 0),
            "a dispatcher" => LoopWithExits.Dispatcher(0, LoopWithExits.Block(6)),
            _ => new StructuredLabelBranchDraft(3),
        };
    }
}
