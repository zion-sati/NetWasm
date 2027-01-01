// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.ControlFlow.Structuring;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Tests.Structuring.DispatcherLabels;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

public sealed class DispatcherEliminationTests
{
    // A branch from the inner loop to the code after both loops leaves two
    // loops at once through the labeled block that names its target, and
    // both headers test whether to enter, so both loops can be rotated.
    [Fact]
    public void LeavesNestedLoopsThroughALabeledBlock()
    {
        var validated = Validate(NestedLoopsWithAnEarlyExitBody());
        var found = validated.Graph.GetBlockAtOffset(27).Index;

        var regions = DraftDescendants(Assert.IsType<StructuredSequenceDraft>(
            new ReducibleControlFlowStructurer(new CilConditionalBranchClassifier(), new ElseIfChainPolicy(2), new IrreducibleCycleSplitter(), new OrderedComparisonArmFinder(), new OrderedChainNestingPolicy()).Structure(validated))).ToArray();

        Assert.DoesNotContain(regions, region => region is StructuredDispatcherDraft);
        Assert.Equal(2, regions.OfType<StructuredLoopDraft>().Count(loop => loop.ConditionBlock is not null));
        Assert.Contains(regions, region => region is StructuredLabeledBlockDraft labeled && labeled.NextBlock == found);
        Assert.Contains(regions, region => region is StructuredLabelBranchDraft branch && branch.TargetBlock == found);
        var blocks = regions.Select(region => region switch
        {
            StructuredBlockDraft block => block.Block.Index,
            StructuredIfDraft conditional => conditional.ConditionBlock.Index,
            StructuredLoopDraft loop => loop.ConditionBlock!.Index,
            _ => -1,
        }).Where(index => index >= 0).ToArray();
        Assert.Equal(validated.Graph.ReachableBlocks.Order(), blocks.Order());
    }

    [Fact]
    public void LabelsTheBranchOverlapThatNeededADispatcher()
    {
        var body = ExtendedLoopOwnershipTests.BranchOverlapWithContainedLoopBody();
        Assert.Contains(Descendants(Structurize(body).Body), region => region is StructuredDispatcher);

        var method = StructureWith(body, DispatcherEliminationPolicy.Reducible);
        var regions = Descendants(method.Body).ToArray();

        Assert.DoesNotContain(regions, region => region is StructuredDispatcher);
        Assert.Single(regions, region => region is StructuredLoop or StructuredLabeledLoop);
        AssertEveryBlockOwnedOnce(method);
    }

    // A flat else-if chain is a labeled block, and a dispatcher in its last arm still needed one: the method's control
    // flow is reducible, so labels replace it.
    [Fact]
    public void LabelsADispatcherInsideAFlatElseIfChain()
    {
        var body = ElseIfChainEndingInABranchOverlapBody();
        var kept = Descendants(StructureWith(body, DispatcherEliminationPolicy.Disabled).Body).ToArray();
        Assert.Contains(kept, region => region is StructuredLabeledBlock labeled &&
            Descendants(labeled.Body).Any(inner => inner is StructuredDispatcher));

        var method = StructureWith(body, DispatcherEliminationPolicy.Reducible);

        Assert.DoesNotContain(Descendants(method.Body), region => region is StructuredDispatcher);
        AssertEveryBlockOwnedOnce(method);
    }

    // A dispatcher anywhere in a sequence counts: in any arm, body, continuation or exit, and inside labeled blocks,
    // labeled loops and nested sequences too.
    [Theory]
    [InlineData("labeled block")]
    [InlineData("labeled loop")]
    [InlineData("sequence")]
    [InlineData("if, true arm")]
    [InlineData("if, false arm")]
    [InlineData("loop body")]
    [InlineData("loop continuation")]
    [InlineData("loop exit")]
    [InlineData("post-test loop body")]
    [InlineData("post-test loop continuation")]
    [InlineData("post-test loop exit")]
    public void FindsADispatcherInsideEveryRegionThatHoldsASequence(string wrapper)
    {
        var block = Validate(NestedLoopsWithAnEarlyExitBody()).Graph.Entry;
        var dispatcher = new StructuredSequenceDraft([new StructuredDispatcherDraft(null, [], [])]);
        var empty = StructuredSequenceDraft.Empty;
        StructuredRegionDraft Wrap(StructuredSequenceDraft inner) => wrapper switch
        {
            "labeled block" => new StructuredLabeledBlockDraft(0, inner),
            "labeled loop" => new StructuredLabeledLoopDraft(0, inner),
            "sequence" => inner,
            "if, true arm" => new StructuredIfDraft(block, inner, empty),
            "if, false arm" => new StructuredIfDraft(block, empty, inner),
            "loop body" => new StructuredLoopDraft(block, true, inner, empty, empty),
            "loop continuation" => new StructuredLoopDraft(block, true, empty, inner, empty),
            "loop exit" => new StructuredLoopDraft(block, true, empty, empty, inner),
            "post-test loop body" => new StructuredPostTestLoopDraft(inner, block, true, empty, empty),
            "post-test loop continuation" => new StructuredPostTestLoopDraft(empty, block, true, inner, empty),
            _ => new StructuredPostTestLoopDraft(empty, block, true, empty, inner),
        };

        Assert.True(StructuredDispatcherDrafts.Contains(new StructuredSequenceDraft([Wrap(dispatcher)])));
        Assert.False(StructuredDispatcherDrafts.Contains(new StructuredSequenceDraft([Wrap(empty)])));
    }

    // Two edges enter the cycle between the blocks at 2 and 6, so neither dominates the other. Copying the blocks at 2
    // and 5 (four instructions) for the edge into the block at 2 leaves the block at 6 the cycle's only entry: labels
    // place it, the copies run before the loop, and the originals own their blocks.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SplitsASmallIrreducibleCycle(bool deadBlock)
    {
        var body = IrreducibleCycleBody(0, deadBlock);
        var validated = Validate(body);

        var draft = new ReducibleControlFlowStructurer(new CilConditionalBranchClassifier(), new ElseIfChainPolicy(2), new IrreducibleCycleSplitter(), new OrderedComparisonArmFinder(), new OrderedChainNestingPolicy())
            .Structure(validated);

        Assert.NotNull(draft);
        var regions = DraftDescendants(draft).ToArray();
        Assert.DoesNotContain(regions, region => region is StructuredDispatcherDraft);
        var placed = regions.Select(region => region switch
        {
            StructuredBlockDraft block => block.Block.StartOffset,
            StructuredIfDraft conditional => conditional.ConditionBlock.StartOffset,
            StructuredLoopDraft loop => loop.ConditionBlock!.StartOffset,
            _ => -1,
        }).Where(offset => offset >= 0).Order().ToArray();
        Assert.Equal([0, 2, 2, 5, 5, 6, 11], placed);
        var method = StructureWith(body, DispatcherEliminationPolicy.Reducible);
        Assert.DoesNotContain(Descendants(method.Body), region => region is StructuredDispatcher);
        var occurrences = Occurrences(method.Body).ToArray();
        var owners = occurrences.Where(occurrence => occurrence.Role == StructuredBlockRole.Owner).ToArray();
        Assert.Equal(method.Blocks.Keys.Select(block => block.Value).Order(), owners.Select(occurrence => occurrence.Block.Value).Order());
        Assert.Equal([2, 5], occurrences
            .Where(occurrence => occurrence.Role == StructuredBlockRole.ExecutingReplica)
            .Select(occurrence => method.Blocks[occurrence.Block].StartOffset)
            .Order());
    }

    // The same cycle with more code on each side than the splitter may copy keeps the dispatcher.
    [Fact]
    public void KeepsTheDispatcherForAnIrreducibleCycleTooLargeToSplit()
    {
        var body = IrreducibleCycleBody(IrreducibleCycleSplitter.MaxCopiedInstructions);

        Assert.Null(new ReducibleControlFlowStructurer(new CilConditionalBranchClassifier(), new ElseIfChainPolicy(2), new IrreducibleCycleSplitter(), new OrderedComparisonArmFinder(), new OrderedChainNestingPolicy()).Structure(Validate(body)));
        Assert.Contains(
            Descendants(StructureWith(body, DispatcherEliminationPolicy.Reducible).Body),
            region => region is StructuredDispatcher);
    }

    // Two branches enter the cycle at its increment (offset 12), which is cheaper to copy than the test, so the test
    // stays its header and the increment's copy is reached from both branches: it is placed under a label of its own,
    // numbered past the method's blocks, and the label names the increment as its origin.
    [Fact]
    public void LabelsACopyEnteredByTwoBranches()
    {
        var body = CopyEnteredByTwoBranchesBody();
        var validated = Validate(body);
        var increment = validated.Graph.Blocks.Single(block => block.StartOffset == 12).Index;

        var draft = new ReducibleControlFlowStructurer(new CilConditionalBranchClassifier(), new ElseIfChainPolicy(2), new IrreducibleCycleSplitter(), new OrderedComparisonArmFinder(), new OrderedChainNestingPolicy())
            .Structure(validated);

        Assert.NotNull(draft);
        var regions = DraftDescendants(draft).ToArray();
        Assert.DoesNotContain(regions, region => region is StructuredDispatcherDraft);
        var copyLabel = Assert.Single(regions.OfType<StructuredLabeledBlockDraft>(), labeled => labeled.OriginBlock is not null);
        Assert.Equal(increment, copyLabel.OriginBlock);
        Assert.True(copyLabel.NextBlock >= validated.Graph.Blocks.Length);
        Assert.All(regions.OfType<StructuredLabeledBlockDraft>().Where(labeled => labeled.OriginBlock is null),
            labeled => Assert.True(labeled.NextBlock < validated.Graph.Blocks.Length));
        var method = StructureWith(body, DispatcherEliminationPolicy.Reducible);
        Assert.DoesNotContain(Descendants(method.Body), region => region is StructuredDispatcher);
        var labeledCopy = Assert.Single(Descendants(method.Body).OfType<StructuredLabeledBlock>(), labeled => labeled.Origin is not null);
        Assert.Equal(BlockAt(method, 12), labeledCopy.Origin);
        Assert.False(method.Blocks.ContainsKey(labeledCopy.Next));
    }

    // A branch enters the cycle at an inner loop (offset 26), which is cheaper to copy than the outer test, so the test
    // stays the header and the inner loop is copied whole. The copied loop's header branches to two blocks inside it,
    // so it is no pre-test loop: it is placed as a labeled loop, numbered past the method's blocks, and the label names
    // the inner loop's header as its origin.
    [Fact]
    public void LabelsACopiedLoop()
    {
        var body = CopiedLoopBody();
        var validated = Validate(body);
        var inner = validated.Graph.Blocks.Single(block => block.StartOffset == 26).Index;

        var draft = new ReducibleControlFlowStructurer(new CilConditionalBranchClassifier(), new ElseIfChainPolicy(2), new IrreducibleCycleSplitter(), new OrderedComparisonArmFinder(), new OrderedChainNestingPolicy())
            .Structure(validated);

        Assert.NotNull(draft);
        var regions = DraftDescendants(draft).ToArray();
        Assert.DoesNotContain(regions, region => region is StructuredDispatcherDraft);
        var copiedLoop = Assert.Single(regions.OfType<StructuredLabeledLoopDraft>(), loop => loop.OriginBlock is not null);
        Assert.Equal(inner, copiedLoop.OriginBlock);
        Assert.True(copiedLoop.HeaderBlock >= validated.Graph.Blocks.Length);
        Assert.Contains(regions.OfType<StructuredLabeledLoopDraft>(), loop => loop.OriginBlock is null && loop.HeaderBlock == inner);
        var method = StructureWith(body, DispatcherEliminationPolicy.Reducible);
        Assert.DoesNotContain(Descendants(method.Body), region => region is StructuredDispatcher);
        var labeledCopy = Assert.Single(Descendants(method.Body).OfType<StructuredLabeledLoop>(), loop => loop.Origin is not null);
        Assert.Equal(BlockAt(method, 26), labeledCopy.Origin);
        Assert.False(method.Blocks.ContainsKey(labeledCopy.Header));
    }

    // An irreducible cycle inside a protected block is split the same way: the protected block's code needs no dispatcher.
    [Fact]
    public void SplitsAnIrreducibleCycleInAProtectedBlock()
    {
        var body = IrreducibleCycleInAProtectedBlockBody();
        var method = StructureWith(body, DispatcherEliminationPolicy.Reducible);

        Assert.DoesNotContain(AllSequences(method).SelectMany(Descendants), region => region is StructuredDispatcher);
        var owners = AllSequences(method).SelectMany(Occurrences)
            .Where(occurrence => occurrence.Role == StructuredBlockRole.Owner)
            .GroupBy(occurrence => occurrence.Block)
            .ToDictionary(group => group.Key, group => group.Count());
        Assert.Equal(method.Blocks.Count, owners.Count);
        Assert.All(owners.Values, count => Assert.Equal(1, count));
    }

    // Labels cannot express the transfers of an exception region, so a method
    // with one keeps whatever structure the dispatcher gave it.
    [Fact]
    public void DeclinesAMethodWithAnExceptionRegion()
    {
        var body = Body(CliValueKind.Void, 0, [],
            I(0, CilOperation.Nop),
            I(1, CilOperation.Leave, new CilOperand.BranchTarget(4)),
            I(2, CilOperation.Nop),
            I(3, CilOperation.EndFinally),
            I(4, CilOperation.Return)) with
        {
            ExceptionRegions = [new(CilExceptionRegionKind.Finally, 0, 2, 2, 2, null, null)],
        };

        Assert.Null(new ReducibleControlFlowStructurer(new CilConditionalBranchClassifier(), new ElseIfChainPolicy(2), new IrreducibleCycleSplitter(), new OrderedComparisonArmFinder(), new OrderedChainNestingPolicy()).Structure(Validate(body)));
    }

    // A protected block whose loop a resumption edge enters at its head and jumps into the middle of, as a lowered
    // runtime-async method's is, and which two branches leave: the structurer that needs a single loop exit routes it
    // through a dispatcher, the reducible one places the protected block's blocks with labels.
    [Fact]
    public void LabelsAProtectedBlockThatNeededADispatcher()
    {
        var body = ResumedLoopInAProtectedBlockBody();
        Assert.Contains(
            AllSequences(StructureWith(body, DispatcherEliminationPolicy.Disabled)).SelectMany(Descendants),
            region => region is StructuredDispatcher);

        var method = StructureWith(body, DispatcherEliminationPolicy.Reducible);
        var protectedRegions = method.ExceptionGroups.Values
            .SelectMany(group => group.ProtectedParts.OfType<StructuredExceptionCode>())
            .SelectMany(code => Descendants(code.Body))
            .ToArray();

        Assert.DoesNotContain(AllSequences(method).SelectMany(Descendants), region => region is StructuredDispatcher);
        Assert.Contains(protectedRegions, region => region is StructuredLoop or StructuredLabeledLoop);
        var owners = AllSequences(method).SelectMany(Occurrences)
            .Where(occurrence => occurrence.Role == StructuredBlockRole.Owner)
            .GroupBy(occurrence => occurrence.Block)
            .ToDictionary(group => group.Key, group => group.Count());
        Assert.Equal(method.Blocks.Count, owners.Count);
        Assert.All(owners.Values, count => Assert.Equal(1, count));
    }

    // A range whose entry does not reach every reachable block of it cannot be placed on its own.
    [Fact]
    public void DeclinesARangeItsEntryDoesNotCover()
    {
        var validated = Validate(ResumedLoopInAProtectedBlockBody());
        var protectedBlocks = validated.Graph.Blocks
            .Where(block => block.StartOffset is >= 6 and < 26)
            .Select(block => block.Index)
            .ToImmutableHashSet<int>();
        var structurer = new ReducibleControlFlowStructurer(new CilConditionalBranchClassifier(), new ElseIfChainPolicy(2), new IrreducibleCycleSplitter(), new OrderedComparisonArmFinder(), new OrderedChainNestingPolicy());

        Assert.NotNull(structurer.Structure(validated, new StructuringRange(validated.Graph.GetBlockAtOffset(6).Index, protectedBlocks)));
        Assert.Null(structurer.Structure(validated, new StructuringRange(validated.Graph.GetBlockAtOffset(24).Index, protectedBlocks)));
    }

    // An endfinally may stand anywhere in its handler, so labels may place one inside an arm (a guard that skips the rest
    // of the handler).
    [Fact]
    public void LaysOutAFinallyHandlerRange()
    {
        var body = Body(CliValueKind.I4, 1, [CliValueKind.I4],
            I(0, CilOperation.Nop),
            I(1, CilOperation.Leave, new CilOperand.BranchTarget(8)),
            I(2, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(3, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(5)),
            I(4, CilOperation.EndFinally),
            I(5, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            I(6, CilOperation.StoreLocal, new CilOperand.Index(0)),
            I(7, CilOperation.EndFinally),
            I(8, CilOperation.LoadLocal, new CilOperand.Index(0)),
            I(9, CilOperation.Return)) with
        {
            ExceptionRegions = [new(CilExceptionRegionKind.Finally, 0, 2, 2, 6, null, null)],
        };
        var validated = Validate(body);
        var handler = validated.Graph.Blocks
            .Where(block => block.StartOffset is >= 2 and < 8)
            .Select(block => block.Index)
            .ToImmutableHashSet<int>();

        Assert.NotNull(new ReducibleControlFlowStructurer(new CilConditionalBranchClassifier(), new ElseIfChainPolicy(2), new IrreducibleCycleSplitter(), new OrderedComparisonArmFinder(), new OrderedChainNestingPolicy())
            .Structure(validated, new StructuringRange(validated.Graph.GetBlockAtOffset(2).Index, handler)));
    }

    // A block outside the range that an edge out of it goes to is laid out where the code that reaches it ends, and what
    // it goes on to is not. It may even end a finally.
    [Fact]
    public void AnExitEndsTheRangesCode()
    {
        var validated = Validate(LoopLeftTwiceInAFinallyBody());
        var graph = validated.Graph;
        int At(int offset) => graph.GetBlockAtOffset(offset).Index;
        ImmutableHashSet<int> loop = [At(2), At(4), At(6)];

        var laid = Structurer().Structure(validated, new StructuringRange(At(2), loop) { Exits = [At(7), At(9)] });
        var blocks = DraftDescendants(Assert.IsType<StructuredSequenceDraft>(laid)).OfType<StructuredBlockDraft>().Select(block => block.Block.Index);

        Assert.Equal([At(6), At(7), At(9)], blocks.Order());
        Assert.NotNull(Structurer().Structure(validated, new StructuringRange(At(2), loop.Union([At(7), At(9)]))));
        Assert.Null(Structurer().Structure(validated, new StructuringRange(At(2), loop) { Exits = [At(7), At(10)] }));
    }

    // Not even where an exit goes back to the range's own blocks: the code after the range takes it there.
    [Fact]
    public void AnExitThatGoesBackToTheRangeMakesNoLoop()
    {
        var range = new StructuringRange(LoopWithExits.At(3), [LoopWithExits.At(3), LoopWithExits.At(5)])
        {
            Exits = [LoopWithExits.At(0), LoopWithExits.At(6)],
        };

        var laid = DraftDescendants(Assert.IsType<StructuredSequenceDraft>(Structurer().Structure(LoopWithExits.Graph, range))).ToArray();

        Assert.DoesNotContain(laid, region => region is StructuredLabeledLoopDraft);
        Assert.Contains(laid, region => region is StructuredBlockDraft block && block.Block.Index == LoopWithExits.At(0));
    }

    // try { 0 } finally { 2: if (x) goto 7; 4: if (x) goto 9; 6: goto 2; 7: nop, goto 9; 9: endfinally } 10: return
    private static CilMethodBody LoopLeftTwiceInAFinallyBody() => Body(CliValueKind.Void, 1, [],
        I(0, CilOperation.Nop),
        I(1, CilOperation.Leave, new CilOperand.BranchTarget(10)),
        I(2, CilOperation.LoadArgument, new CilOperand.Index(0)),
        I(3, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(7)),
        I(4, CilOperation.LoadArgument, new CilOperand.Index(0)),
        I(5, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(9)),
        I(6, CilOperation.Branch, new CilOperand.BranchTarget(2)),
        I(7, CilOperation.Nop),
        I(8, CilOperation.Branch, new CilOperand.BranchTarget(9)),
        I(9, CilOperation.EndFinally),
        I(10, CilOperation.Return)) with
    {
        ExceptionRegions = [new(CilExceptionRegionKind.Finally, 0, 2, 2, 8, null, null)],
    };

    // After a protected block, which keeps the method from being laid out as a whole.
    [Fact]
    public void LabelsADispatcherBesideAProtectedBlock()
    {
        var body = AfterAProtectedBlock(ExtendedLoopOwnershipTests.BranchOverlapWithContainedLoopBody());
        Assert.Contains(Descendants(StructureWith(body, DispatcherEliminationPolicy.Disabled).Body), region => region is StructuredDispatcher);

        var method = StructureWith(body, DispatcherEliminationPolicy.Reducible);

        Assert.DoesNotContain(Descendants(method.Body), region => region is StructuredDispatcher);
    }

    // try { } finally { } 4: the body
    private static CilMethodBody AfterAProtectedBlock(CilMethodBody body) => body with
    {
        Instructions =
        [
            I(0, CilOperation.Nop),
            I(1, CilOperation.Nop),
            I(2, CilOperation.Leave, new CilOperand.BranchTarget(4)),
            I(3, CilOperation.EndFinally),
            .. body.Instructions.Select(instruction => I(instruction.Offset + 4, instruction.Operation,
                instruction.Operand is CilOperand.BranchTarget target ? new CilOperand.BranchTarget(target.Offset + 4) : instruction.Operand)),
        ],
        ExceptionRegions = [new(CilExceptionRegionKind.Finally, 1, 2, 3, 1, null, null)],
    };

    [Fact]
    public void RejectsAMissingCollaborator()
    {
        Assert.Equal("conditionalBranches",
            Assert.Throws<ArgumentNullException>(() =>
                new ReducibleControlFlowStructurer(null!, new ElseIfChainPolicy(2), new IrreducibleCycleSplitter(), new OrderedComparisonArmFinder(), new OrderedChainNestingPolicy())).ParamName);
        Assert.Equal("elseIfChains",
            Assert.Throws<ArgumentNullException>(() =>
                new ReducibleControlFlowStructurer(new CilConditionalBranchClassifier(), null!, new IrreducibleCycleSplitter(), new OrderedComparisonArmFinder(), new OrderedChainNestingPolicy())).ParamName);
        Assert.Equal("cycleSplitter",
            Assert.Throws<ArgumentNullException>(() =>
                new ReducibleControlFlowStructurer(new CilConditionalBranchClassifier(), new ElseIfChainPolicy(2), null!, new OrderedComparisonArmFinder(), new OrderedChainNestingPolicy())).ParamName);
        Assert.Equal("orderedArms",
            Assert.Throws<ArgumentNullException>(() =>
                new ReducibleControlFlowStructurer(new CilConditionalBranchClassifier(), new ElseIfChainPolicy(2), new IrreducibleCycleSplitter(), null!, new OrderedChainNestingPolicy())).ParamName);
        Assert.Equal("orderedNesting",
            Assert.Throws<ArgumentNullException>(() =>
                new ReducibleControlFlowStructurer(new CilConditionalBranchClassifier(), new ElseIfChainPolicy(2), new IrreducibleCycleSplitter(), new OrderedComparisonArmFinder(), null!)).ParamName);
    }

    // if (x != 0) x++; return x; the join follows both the condition and the increment, so it is labeled, and the arm
    // that goes straight to it is a branch to its label.
    [Fact]
    public void BranchesToALabeledJoinFromTheArmThatSkipsTheCode()
    {
        var validated = Validate(Body(
            CliValueKind.I4,
            2,
            [],
            I(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(1, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(6)),
            I(2, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(3, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            I(4, CilOperation.Add),
            I(5, CilOperation.StoreArgument, new CilOperand.Index(0)),
            I(6, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(7, CilOperation.Return)));
        var join = validated.Graph.GetBlockAtOffset(6).Index;

        var draft = Structurer().Structure(validated);

        Assert.NotNull(draft);
        var conditional = Assert.Single(DraftDescendants(draft).OfType<StructuredIfDraft>());
        Assert.Contains(new[] { conditional.WhenTrue, conditional.WhenFalse }, arm =>
            arm.Regions.SequenceEqual([new StructuredLabelBranchDraft(join)]));
        Assert.Contains(new[] { conditional.WhenTrue, conditional.WhenFalse }, arm =>
            arm.Regions is [StructuredBlockDraft { Block.StartOffset: 2 }, StructuredLabelBranchDraft { TargetBlock: var target }] &&
            target == join);
    }

    // A while loop as C# compilers lay it out: the condition after the body, entered by a branch, and branching back
    // into the body when it holds. The condition is a pre-test loop's whose body is its first successor. A block no
    // path reaches may branch to the condition too; it is no latch of the loop.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PlacesABottomLaidWhileLoopAsAPreTestLoop(bool deadBranchToTheCondition)
    {
        var validated = Validate(WhileLoopBody(deadBranchToTheCondition));

        var draft = Structurer().Structure(validated);

        Assert.NotNull(draft);
        var loop = Assert.Single(DraftDescendants(draft).OfType<StructuredLoopDraft>());
        Assert.Equal(5, loop.ConditionBlock?.StartOffset);
        Assert.True(loop.ContinueWhenConditionTrue);
        Assert.Collection(loop.Body.Regions,
            region => Assert.Equal(1, Assert.IsType<StructuredBlockDraft>(region).Block.StartOffset),
            region => Assert.IsType<StructuredLoopContinueDraft>(region));
    }

    [Fact]
    public void DisabledPolicyKeepsTheDispatcher() =>
        Assert.Contains(
            Descendants(StructureWith(ExtendedLoopOwnershipTests.BranchOverlapWithContainedLoopBody(), DispatcherEliminationPolicy.Disabled).Body),
            region => region is StructuredDispatcher);

    private static StructuredMethod StructureWith(
        CilMethodBody body,
        DispatcherEliminationPolicy policy,
        BranchPrefixDuplicationPolicy duplication = BranchPrefixDuplicationPolicy.SizeAware) =>
        new ValidatedStructuredMethodBuilderFactory()
            .Create(duplication, policy)
            .Build(Validate(body));

    private static StructuredBlockId BlockAt(StructuredMethod method, int offset) =>
        Assert.Single(method.Blocks, block => block.Value.StartOffset == offset).Key;

    private static void AssertEveryBlockOwnedOnce(StructuredMethod method)
    {
        var owners = Occurrences(method.Body)
            .Where(occurrence => occurrence.Role == StructuredBlockRole.Owner)
            .GroupBy(occurrence => occurrence.Block)
            .ToDictionary(group => group.Key, group => group.Count());
        Assert.Equal(method.Blocks.Count, owners.Count);
        Assert.All(owners.Values, count => Assert.Equal(1, count));
        Assert.DoesNotContain(Occurrences(method.Body), occurrence => occurrence.Role != StructuredBlockRole.Owner);
    }

    // for (i = 0; i < n; i++) for (j = 0; j < 3; j++) if (i + j == n) return i * j;
    // return -1;
    private static CilMethodBody NestedLoopsWithAnEarlyExitBody() =>
        Body(
            CliValueKind.I4,
            2,
            [CliValueKind.I4, CliValueKind.I4],
            I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            I(1, CilOperation.StoreLocal, new CilOperand.Index(0)),
            I(2, CilOperation.LoadLocal, new CilOperand.Index(0)),
            I(3, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(4, CilOperation.BranchIfGreaterThanOrEqualSigned, new CilOperand.BranchTarget(25)),
            I(5, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            I(6, CilOperation.StoreLocal, new CilOperand.Index(1)),
            I(7, CilOperation.LoadLocal, new CilOperand.Index(1)),
            I(8, CilOperation.LoadInt32, new CilOperand.ConstantI4(3)),
            I(9, CilOperation.BranchIfGreaterThanOrEqualSigned, new CilOperand.BranchTarget(20)),
            I(10, CilOperation.LoadLocal, new CilOperand.Index(0)),
            I(11, CilOperation.LoadLocal, new CilOperand.Index(1)),
            I(12, CilOperation.Add),
            I(13, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(14, CilOperation.BranchIfEqual, new CilOperand.BranchTarget(27)),
            I(15, CilOperation.LoadLocal, new CilOperand.Index(1)),
            I(16, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            I(17, CilOperation.Add),
            I(18, CilOperation.StoreLocal, new CilOperand.Index(1)),
            I(19, CilOperation.Branch, new CilOperand.BranchTarget(7)),
            I(20, CilOperation.LoadLocal, new CilOperand.Index(0)),
            I(21, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            I(22, CilOperation.Add),
            I(23, CilOperation.StoreLocal, new CilOperand.Index(0)),
            I(24, CilOperation.Branch, new CilOperand.BranchTarget(2)),
            I(25, CilOperation.LoadInt32, new CilOperand.ConstantI4(-1)),
            I(26, CilOperation.Return),
            I(27, CilOperation.LoadLocal, new CilOperand.Index(0)),
            I(28, CilOperation.LoadLocal, new CilOperand.Index(1)),
            I(29, CilOperation.Multiply),
            I(30, CilOperation.Return));

    // r = n == 10 ? 1 : n == 11 ? 2 : ... n == 14 ? 5 : (the branch overlap, with each return storing r instead);
    // return r * 2 + 1;
    private static CilMethodBody ElseIfChainEndingInABranchOverlapBody() =>
        Body(
            CliValueKind.I4,
            2,
            [CliValueKind.I4, CliValueKind.I4],
            I(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(1, CilOperation.LoadInt32, new CilOperand.ConstantI4(10)),
            I(2, CilOperation.BranchIfNotEqual, new CilOperand.BranchTarget(6)),
            I(3, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            I(4, CilOperation.StoreLocal, new CilOperand.Index(1)),
            I(5, CilOperation.Branch, new CilOperand.BranchTarget(60)),
            I(6, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(7, CilOperation.LoadInt32, new CilOperand.ConstantI4(11)),
            I(8, CilOperation.BranchIfNotEqual, new CilOperand.BranchTarget(12)),
            I(9, CilOperation.LoadInt32, new CilOperand.ConstantI4(2)),
            I(10, CilOperation.StoreLocal, new CilOperand.Index(1)),
            I(11, CilOperation.Branch, new CilOperand.BranchTarget(60)),
            I(12, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(13, CilOperation.LoadInt32, new CilOperand.ConstantI4(12)),
            I(14, CilOperation.BranchIfNotEqual, new CilOperand.BranchTarget(18)),
            I(15, CilOperation.LoadInt32, new CilOperand.ConstantI4(3)),
            I(16, CilOperation.StoreLocal, new CilOperand.Index(1)),
            I(17, CilOperation.Branch, new CilOperand.BranchTarget(60)),
            I(18, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(19, CilOperation.LoadInt32, new CilOperand.ConstantI4(13)),
            I(20, CilOperation.BranchIfNotEqual, new CilOperand.BranchTarget(24)),
            I(21, CilOperation.LoadInt32, new CilOperand.ConstantI4(4)),
            I(22, CilOperation.StoreLocal, new CilOperand.Index(1)),
            I(23, CilOperation.Branch, new CilOperand.BranchTarget(60)),
            I(24, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(25, CilOperation.LoadInt32, new CilOperand.ConstantI4(14)),
            I(26, CilOperation.BranchIfNotEqual, new CilOperand.BranchTarget(30)),
            I(27, CilOperation.LoadInt32, new CilOperand.ConstantI4(5)),
            I(28, CilOperation.StoreLocal, new CilOperand.Index(1)),
            I(29, CilOperation.Branch, new CilOperand.BranchTarget(60)),
            I(30, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(31, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(35)),
            I(32, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(33, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(49)),
            I(34, CilOperation.Branch, new CilOperand.BranchTarget(55)),
            I(35, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            I(36, CilOperation.StoreLocal, new CilOperand.Index(0)),
            I(37, CilOperation.LoadLocal, new CilOperand.Index(0)),
            I(38, CilOperation.LoadInt32, new CilOperand.ConstantI4(3)),
            I(39, CilOperation.BranchIfGreaterThanOrEqualSigned, new CilOperand.BranchTarget(45)),
            I(40, CilOperation.LoadLocal, new CilOperand.Index(0)),
            I(41, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            I(42, CilOperation.Add),
            I(43, CilOperation.StoreLocal, new CilOperand.Index(0)),
            I(44, CilOperation.Branch, new CilOperand.BranchTarget(37)),
            I(45, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(46, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            I(47, CilOperation.BranchIfEqual, new CilOperand.BranchTarget(49)),
            I(48, CilOperation.Branch, new CilOperand.BranchTarget(55)),
            I(49, CilOperation.Branch, new CilOperand.BranchTarget(50)),
            I(50, CilOperation.Branch, new CilOperand.BranchTarget(51)),
            I(51, CilOperation.Branch, new CilOperand.BranchTarget(52)),
            I(52, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            I(53, CilOperation.StoreLocal, new CilOperand.Index(1)),
            I(54, CilOperation.Branch, new CilOperand.BranchTarget(60)),
            I(55, CilOperation.Branch, new CilOperand.BranchTarget(56)),
            I(56, CilOperation.Branch, new CilOperand.BranchTarget(57)),
            I(57, CilOperation.Branch, new CilOperand.BranchTarget(58)),
            I(58, CilOperation.LoadInt32, new CilOperand.ConstantI4(2)),
            I(59, CilOperation.StoreLocal, new CilOperand.Index(1)),
            I(60, CilOperation.LoadLocal, new CilOperand.Index(1)),
            I(61, CilOperation.LoadInt32, new CilOperand.ConstantI4(2)),
            I(62, CilOperation.Multiply),
            I(63, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            I(64, CilOperation.Add),
            I(65, CilOperation.Return));

    // i = 0; state = n & 1;
    // try {
    //   head: if (state != 0) goto resumed;          (the resumption edge, into the loop's body)
    //         if (i >= n) leave done;
    //         if (i == 7) leave suspended;
    //   resumed: i++; state = 0; goto head;
    // } finally { }
    // done: return i; suspended: return -1;
    private static CilMethodBody ResumedLoopInAProtectedBlockBody() =>
        Body(
            CliValueKind.I4,
            2,
            [CliValueKind.I4, CliValueKind.I4],
            I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            I(1, CilOperation.StoreLocal, new CilOperand.Index(0)),
            I(2, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(3, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            I(4, CilOperation.BitwiseAnd),
            I(5, CilOperation.StoreLocal, new CilOperand.Index(1)),
            I(6, CilOperation.LoadLocal, new CilOperand.Index(1)),
            I(7, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(9)),
            I(8, CilOperation.Branch, new CilOperand.BranchTarget(17)),
            I(9, CilOperation.LoadLocal, new CilOperand.Index(0)),
            I(10, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(11, CilOperation.BranchIfGreaterThanOrEqualSigned, new CilOperand.BranchTarget(24)),
            I(12, CilOperation.LoadLocal, new CilOperand.Index(0)),
            I(13, CilOperation.LoadInt32, new CilOperand.ConstantI4(7)),
            I(14, CilOperation.BranchIfEqual, new CilOperand.BranchTarget(25)),
            I(15, CilOperation.Nop),
            I(16, CilOperation.Nop),
            I(17, CilOperation.LoadLocal, new CilOperand.Index(0)),
            I(18, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            I(19, CilOperation.Add),
            I(20, CilOperation.StoreLocal, new CilOperand.Index(0)),
            I(21, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            I(22, CilOperation.StoreLocal, new CilOperand.Index(1)),
            I(23, CilOperation.Branch, new CilOperand.BranchTarget(6)),
            I(24, CilOperation.Leave, new CilOperand.BranchTarget(28)),
            I(25, CilOperation.Leave, new CilOperand.BranchTarget(30)),
            I(26, CilOperation.Nop),
            I(27, CilOperation.EndFinally),
            I(28, CilOperation.LoadLocal, new CilOperand.Index(0)),
            I(29, CilOperation.Return),
            I(30, CilOperation.LoadInt32, new CilOperand.ConstantI4(-1)),
            I(31, CilOperation.Return)) with
        {
            ExceptionRegions = [new(CilExceptionRegionKind.Finally, 6, 20, 26, 2, null, null)],
        };

    // The method's body and every sequence its exception groups hold.
    private static IEnumerable<StructuredSequence> AllSequences(StructuredMethod method) =>
        [method.Body, .. method.ExceptionGroups.Values.SelectMany(group => (IEnumerable<StructuredSequence>)[
            .. group.ProtectedParts.OfType<StructuredExceptionCode>().Select(code => code.Body),
            .. group.Clauses.Select(clause => clause.HandlerBody),
            .. group.Clauses.Where(clause => clause.FilterBody is not null).Select(clause => clause.FilterBody!),
            .. group.NormalContinuations.Select(continuation => continuation.Body)])];

    // if (n == 0) goto test; increment: n++; test: if (n > 10) return 0; goto increment; with padding nops at the start
    // of the test and of the increment, and optionally a dead block after the return.
    private static CilMethodBody IrreducibleCycleBody(int padding = 0, bool deadBlock = false)
    {
        var instructions = new List<CilInstruction>();
        var test = 2;
        var increment = test + padding + 4;
        var exit = increment + padding + 5;
        void Add(CilOperation operation, CilOperand? operand = null) => instructions.Add(I(instructions.Count, operation, operand));
        Add(CilOperation.LoadArgument, new CilOperand.Index(0));
        Add(CilOperation.BranchIfTrue, new CilOperand.BranchTarget(increment));
        for (var index = 0; index < padding; index++)
        {
            Add(CilOperation.Nop);
        }
        Add(CilOperation.LoadArgument, new CilOperand.Index(0));
        Add(CilOperation.LoadInt32, new CilOperand.ConstantI4(10));
        Add(CilOperation.BranchIfGreaterThanSigned, new CilOperand.BranchTarget(exit));
        Add(CilOperation.Branch, new CilOperand.BranchTarget(increment));
        for (var index = 0; index < padding; index++)
        {
            Add(CilOperation.Nop);
        }
        Add(CilOperation.LoadArgument, new CilOperand.Index(0));
        Add(CilOperation.LoadInt32, new CilOperand.ConstantI4(1));
        Add(CilOperation.Add);
        Add(CilOperation.StoreArgument, new CilOperand.Index(0));
        Add(CilOperation.Branch, new CilOperand.BranchTarget(test));
        Add(CilOperation.LoadInt32, new CilOperand.ConstantI4(0));
        Add(CilOperation.Return);
        if (deadBlock)
        {
            Add(CilOperation.LoadInt32, new CilOperand.ConstantI4(1));
            Add(CilOperation.Return);
        }
        return Body(CliValueKind.I4, 2, [], [.. instructions]);
    }

    // if (x == 1) goto Increment; if (x == 2) goto Increment; Test: if (x > 10) return 0; Increment: x++; goto Test;
    // with three nops in the test, so the increment is the cheaper block to copy.
    private static CilMethodBody CopyEnteredByTwoBranchesBody() =>
        Body(
            CliValueKind.I4,
            2,
            [],
            I(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(1, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            I(2, CilOperation.BranchIfEqual, new CilOperand.BranchTarget(12)),
            I(3, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(4, CilOperation.LoadInt32, new CilOperand.ConstantI4(2)),
            I(5, CilOperation.BranchIfEqual, new CilOperand.BranchTarget(12)),
            I(6, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(7, CilOperation.Nop),
            I(8, CilOperation.Nop),
            I(9, CilOperation.Nop),
            I(10, CilOperation.LoadInt32, new CilOperand.ConstantI4(10)),
            I(11, CilOperation.BranchIfGreaterThanSigned, new CilOperand.BranchTarget(17)),
            I(12, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(13, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            I(14, CilOperation.Add),
            I(15, CilOperation.StoreArgument, new CilOperand.Index(0)),
            I(16, CilOperation.Branch, new CilOperand.BranchTarget(6)),
            I(17, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            I(18, CilOperation.Return));

    // if (x == 1) goto Inner; Test: if (x > 100) return 0; Inner: if (x < 2) { } else { } x++;
    // if ((x & 3) != 0) goto Inner; goto Test; with twenty nops in the test, so the inner loop is the cheaper part
    // of the cycle to copy.
    private static CilMethodBody CopiedLoopBody() =>
        Body(
            CliValueKind.I4,
            2,
            [],
            I(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(1, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            I(2, CilOperation.BranchIfEqual, new CilOperand.BranchTarget(26)),
            I(3, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(4, CilOperation.Nop),
            I(5, CilOperation.Nop),
            I(6, CilOperation.Nop),
            I(7, CilOperation.Nop),
            I(8, CilOperation.Nop),
            I(9, CilOperation.Nop),
            I(10, CilOperation.Nop),
            I(11, CilOperation.Nop),
            I(12, CilOperation.Nop),
            I(13, CilOperation.Nop),
            I(14, CilOperation.Nop),
            I(15, CilOperation.Nop),
            I(16, CilOperation.Nop),
            I(17, CilOperation.Nop),
            I(18, CilOperation.Nop),
            I(19, CilOperation.Nop),
            I(20, CilOperation.Nop),
            I(21, CilOperation.Nop),
            I(22, CilOperation.Nop),
            I(23, CilOperation.Nop),
            I(24, CilOperation.LoadInt32, new CilOperand.ConstantI4(100)),
            I(25, CilOperation.BranchIfGreaterThanSigned, new CilOperand.BranchTarget(41)),
            I(26, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(27, CilOperation.LoadInt32, new CilOperand.ConstantI4(2)),
            I(28, CilOperation.BranchIfLessThanSigned, new CilOperand.BranchTarget(31)),
            I(29, CilOperation.Nop),
            I(30, CilOperation.Branch, new CilOperand.BranchTarget(32)),
            I(31, CilOperation.Nop),
            I(32, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(33, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            I(34, CilOperation.Add),
            I(35, CilOperation.StoreArgument, new CilOperand.Index(0)),
            I(36, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(37, CilOperation.LoadInt32, new CilOperand.ConstantI4(3)),
            I(38, CilOperation.BitwiseAnd),
            I(39, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(26)),
            I(40, CilOperation.Branch, new CilOperand.BranchTarget(3)),
            I(41, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            I(42, CilOperation.Return));

    // goto Test; Body: x++; Test: if (x < 10) goto Body; return x; and, after the return, a block no path reaches that
    // branches to the test.
    private static CilMethodBody WhileLoopBody(bool deadBranchToTheCondition)
    {
        CilInstruction[] instructions =
        [
            I(0, CilOperation.Branch, new CilOperand.BranchTarget(5)),
            I(1, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(2, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            I(3, CilOperation.Add),
            I(4, CilOperation.StoreArgument, new CilOperand.Index(0)),
            I(5, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(6, CilOperation.LoadInt32, new CilOperand.ConstantI4(10)),
            I(7, CilOperation.BranchIfLessThanSigned, new CilOperand.BranchTarget(1)),
            I(8, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(9, CilOperation.Return),
        ];
        CilInstruction[] dead = deadBranchToTheCondition ? [I(10, CilOperation.Branch, new CilOperand.BranchTarget(5))] : [];
        return Body(CliValueKind.I4, 2, [], [.. instructions, .. dead]);
    }

    private static ReducibleControlFlowStructurer Structurer() =>
        new(new CilConditionalBranchClassifier(), new ElseIfChainPolicy(2), new IrreducibleCycleSplitter(),
            new OrderedComparisonArmFinder(), new OrderedChainNestingPolicy());

    // try { the cycle of IrreducibleCycleBody, leaving instead of returning } finally { } return 0;
    private static CilMethodBody IrreducibleCycleInAProtectedBlockBody() =>
        Body(
            CliValueKind.I4,
            2,
            [],
            I(0, CilOperation.Nop),
            I(1, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(2, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(7)),
            I(3, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(4, CilOperation.LoadInt32, new CilOperand.ConstantI4(10)),
            I(5, CilOperation.BranchIfGreaterThanSigned, new CilOperand.BranchTarget(12)),
            I(6, CilOperation.Branch, new CilOperand.BranchTarget(7)),
            I(7, CilOperation.LoadArgument, new CilOperand.Index(0)),
            I(8, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            I(9, CilOperation.Add),
            I(10, CilOperation.StoreArgument, new CilOperand.Index(0)),
            I(11, CilOperation.Branch, new CilOperand.BranchTarget(3)),
            I(12, CilOperation.Leave, new CilOperand.BranchTarget(14)),
            I(13, CilOperation.EndFinally),
            I(14, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            I(15, CilOperation.Return)) with
        {
            ExceptionRegions = [new(CilExceptionRegionKind.Finally, 1, 12, 13, 1, null, null)],
        };

    private static IEnumerable<StructuredRegionDraft> DraftDescendants(StructuredSequenceDraft sequence)
    {
        foreach (var region in sequence.Regions)
        {
            yield return region;
            IEnumerable<StructuredSequenceDraft> children = region switch
            {
                StructuredIfDraft conditional => [conditional.WhenTrue, conditional.WhenFalse],
                StructuredLoopDraft loop => [loop.Body, loop.ContinueBody, loop.ExitBody],
                StructuredLabeledBlockDraft labeled => [labeled.Body],
                StructuredLabeledLoopDraft labeled => [labeled.Body],
                _ => [],
            };
            foreach (var child in children.SelectMany(DraftDescendants))
            {
                yield return child;
            }
        }
    }

    private static IEnumerable<StructuredRegion> Descendants(StructuredSequence sequence)
    {
        foreach (var region in sequence.Regions)
        {
            yield return region;
            foreach (var child in Children(region).SelectMany(Descendants))
            {
                yield return child;
            }
        }
    }

    private static IEnumerable<StructuredBlockOccurrence> Occurrences(StructuredSequence sequence)
    {
        foreach (var region in sequence.Regions)
        {
            switch (region)
            {
                case StructuredCode code:
                    yield return code.Occurrence;
                    break;
                case StructuredIf conditional:
                    yield return conditional.Condition;
                    break;
                case StructuredLoop { Condition: { } condition }:
                    yield return condition;
                    break;
                case StructuredPostTestLoop loop:
                    yield return loop.Condition;
                    break;
                case StructuredDispatcher dispatcher:
                    foreach (var block in dispatcher.Blocks)
                    {
                        yield return block.Occurrence;
                    }
                    break;
            }
            foreach (var occurrence in Children(region).SelectMany(Occurrences))
            {
                yield return occurrence;
            }
        }
    }

    private static IEnumerable<StructuredSequence> Children(StructuredRegion region) => region switch
    {
        StructuredIf conditional => [conditional.WhenTrue, conditional.WhenFalse],
        StructuredLoop loop => [loop.Body, loop.ContinueBody, loop.ExitBody],
        StructuredPostTestLoop loop => [loop.Body, loop.ContinueBody, loop.ExitBody],
        StructuredDispatcher dispatcher => dispatcher.Exits.Select(exit => exit.Body),
        StructuredLabeledBlock labeled => [labeled.Body],
        StructuredLabeledLoop labeled => [labeled.Body],
        _ => [],
    };
}
