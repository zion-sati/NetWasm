// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.ControlFlow.Structuring.DispatcherLabels;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring.DispatcherLabels;

using static ControlFlowTestSupport;

public sealed class DispatcherExitClassifierTests
{
    private static readonly ImmutableHashSet<int> Blocks = [0, 1];

    private static readonly ControlFlowGraph Handlers = Validate(Body(CliValueKind.Void, 0, [],
        I(0, CilOperation.Nop),
        I(1, CilOperation.Leave, new CilOperand.BranchTarget(3)),
        I(2, CilOperation.EndFinally),
        I(3, CilOperation.Return)) with
    {
        ExceptionRegions = [new(CilExceptionRegionKind.Finally, 0, 2, 2, 1, null, null)],
    }).Graph;

    private static readonly ControlFlowGraph Filter = Validate(Body(CliValueKind.Void, 1, [],
        I(0, CilOperation.Leave, new CilOperand.BranchTarget(6)),
        I(1, CilOperation.Pop),
        I(2, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
        I(3, CilOperation.EndFilter),
        I(4, CilOperation.Pop),
        I(5, CilOperation.Leave, new CilOperand.BranchTarget(6)),
        I(6, CilOperation.Return)) with
    {
        ExceptionRegions = [new(CilExceptionRegionKind.Filter, 0, 1, 4, 2, null, 1)],
    }).Graph;

    [Theory]
    [InlineData("code", (int)DispatcherExitKind.Leaves)]
    [InlineData("nothing", (int)DispatcherExitKind.Leaves)]
    [InlineData("a protected block", (int)DispatcherExitKind.Leaves)]
    [InlineData("a protected block that goes back", (int)DispatcherExitKind.NeedsDispatcher)]
    [InlineData("goes back", (int)DispatcherExitKind.GoesBack)]
    [InlineData("the end of a finally", (int)DispatcherExitKind.NeedsDispatcher)]
    [InlineData("the end of a filter", (int)DispatcherExitKind.NeedsDispatcher)]
    public void AnExitIsWhatItsCodeDoesAnywhereInIt(string exit, int kind)
    {
        var region = Region(exit);
        var sequence = new StructuredSequenceDraft(region is null ? [] : [LoopWithExits.Block(0), region]);
        var classifier = new DispatcherExitClassifier();

        Assert.Equal((DispatcherExitKind)kind, classifier.Classify(sequence, Blocks));
        Assert.Equal((DispatcherExitKind)kind, classifier.Classify(new([sequence]), Blocks));
        Assert.Equal((DispatcherExitKind)kind, classifier.Classify(new([new StructuredLabeledBlockDraft(3, sequence)]), Blocks));
        // Between a dispatcher in the exit and its own exits.
        Assert.Equal(DispatcherExitKind.Leaves, classifier.Classify(new([new StructuredDispatcherDraft(0, [], [new(7, sequence)])]), Blocks));
    }

    [Fact]
    public void CodeThatGoesBackBesideAProtectedBlockOrADispatcherNeedsTheDispatcher()
    {
        var back = new StructuredDispatcherContinueDraft(1);
        var classifier = new DispatcherExitClassifier();

        Assert.Equal(DispatcherExitKind.NeedsDispatcher, classifier.Classify(new([Region("a protected block")!, back]), Blocks));
        Assert.Equal(DispatcherExitKind.NeedsDispatcher, classifier.Classify(new([new StructuredDispatcherDraft(0, [], []), back]), Blocks));
    }

    // Falling out of the nested dispatcher's exit goes on with the block it selected, 1 or 7.
    [Theory]
    [InlineData(1, (int)DispatcherExitKind.NeedsDispatcher)]
    [InlineData(7, (int)DispatcherExitKind.Leaves)]
    public void ANestedDispatcherThatSelectsABlockOfTheDispatchersGoesBackToIt(int target, int kind)
    {
        var nested = new StructuredDispatcherDraft(null, [], [new(6, StructuredSequenceDraft.Empty), new(target, StructuredSequenceDraft.Empty)]);
        var classifier = new DispatcherExitClassifier();

        Assert.Equal((DispatcherExitKind)kind, classifier.Classify(new([Region("a protected block")!, nested]), Blocks));
        Assert.Equal((DispatcherExitKind)kind, classifier.Classify(new([new StructuredDispatcherDraft(0, [], [new(8, new([nested]))])]), Blocks));
    }

    [Fact]
    public void RejectsMissingBlocks() =>
        Assert.Equal("blocks", Assert.Throws<ArgumentNullException>(() => new DispatcherExitClassifier().Classify(StructuredSequenceDraft.Empty, null!)).ParamName);

    private static StructuredRegionDraft? Region(string exit) => exit switch
    {
        "code" => LoopWithExits.Block(6),
        "a protected block" => new StructuredExceptionRegionDraft(Group, 0),
        "a protected block that goes back" => new StructuredExceptionRegionDraft(Group, null) { DispatcherContinuations = [0] },
        "goes back" => new StructuredDispatcherContinueDraft(1),
        "the end of a finally" => new StructuredBlockDraft(Handlers.GetBlockAtOffset(2)),
        "the end of a filter" => new StructuredBlockDraft(Filter.GetBlockAtOffset(1)),
        _ => null,
    };

    private static StructuredExceptionGroupDraft Group { get; } = new(0, 1, [], [], []);
}
