// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

using static ControlFlowTestSupport;

// Methods laid out by labels: where each protected block and the code after it stands.
public sealed class LabeledMethodLayoutBuilderFactoryTests
{
    [Fact]
    public void AWayOnThatTwoBlocksTakeIsALabelAroundThem()
    {
        var il = new Il();
        var start = il.Count;
        Condition(il, "Skip");
        il.Emit(CilOperation.Leave, "Next");
        il.Label("Skip");
        il.Emit(CilOperation.Leave, "End");
        var handler = Catch(il, start, "Next");
        il.Label("Next");
        il.Emit(CilOperation.Nop);
        End(il);
        var validated = Validate(il.Body(handler));

        var body = Lay(validated);

        var region = Assert.Single(Regions(body));
        Assert.Equal(1, region.Group.NormalContinuations.Count(continuation =>
            continuation.Body.Regions is [StructuredLabelBranchDraft]));
        Assert.NotNull(region.FallthroughContinuationIndex);
        Assert.Equal(validated.Graph.ReachableBlocks.Order(), Blocks(body).Order());
    }

    // The code after the outer block belongs to it: the inner one's way there has none of its own.
    [Fact]
    public void ABlockThatOnlyLeavesTheOneAroundItIsFollowedByNothing()
    {
        var il = new Il();
        var start = il.Count;
        il.Emit(CilOperation.Nop);
        il.Emit(CilOperation.Leave, "End");
        var inner = Catch(il, start, "End");
        var outer = Catch(il, start, "End");
        End(il);

        var regions = Regions(Lay(Validate(il.Body(inner, outer))));

        Assert.Equal([0, null], regions.Select(region => region.FallthroughContinuationIndex));
        Assert.All(regions.SelectMany(region => region.Group.NormalContinuations), continuation => Assert.Empty(continuation.Body.Regions));
    }

    // The block and the other arm go on at the same place: the arm is the protected block, not the code it starts with.
    [Fact]
    public void AnArmMayBeAProtectedBlock()
    {
        var il = new Il();
        Condition(il, "Other");
        var start = il.Count;
        il.Emit(CilOperation.Nop);
        il.Emit(CilOperation.Leave, "End");
        var handler = Catch(il, start, "End");
        il.Label("Other");
        il.Emit(CilOperation.Nop);
        End(il);
        var validated = Validate(il.Body(handler));

        var body = Lay(validated);

        Assert.Single(Regions(body));
        Assert.Equal(validated.Graph.ReachableBlocks.Order(), Blocks(body).Order());
    }

    [Fact]
    public void ALoopEnteredAtTwoPlacesBesideAProtectedBlockHasNoForm()
    {
        var il = new Il();
        var start = il.Count;
        Condition(il, "ToSecond");
        il.Emit(CilOperation.Leave, "First");
        il.Label("ToSecond");
        il.Emit(CilOperation.Leave, "Second");
        var handler = Catch(il, start, "End");
        il.Label("First");
        Condition(il, "End");
        il.Label("Second");
        il.Emit(CilOperation.Nop);
        il.Emit(CilOperation.Branch, "First");
        End(il);

        Assert.Throws<StructuredMethodValidationException>(() => Lay(Validate(il.Body(handler))));
    }

    private static StructuredSequenceDraft Lay(ValidatedControlFlowGraph validated) => LabeledMethodLayoutBuilderFactory.Create(
        new ReducibleControlFlowStructurer(new CilConditionalBranchClassifier(), new ElseIfChainPolicy(2), new IrreducibleCycleSplitter(),
            new OrderedComparisonArmFinder(), new OrderedChainNestingPolicy()),
        new NestedFlowClassifier(new ProtectedPartStartReader(), new TryTreeBuilder(), new PartTransferClassifier()),
        new NormalLeaveTargetFinder()).Build(validated).Body;

    private static void Condition(Il il, string target)
    {
        il.Emit(CilOperation.LoadLocal, new CilOperand.Index(0));
        il.Emit(CilOperation.BranchIfTrue, target);
    }

    private static CilExceptionRegion Catch(Il il, int start, string target)
    {
        var handler = il.Count;
        il.Emit(CilOperation.Pop);
        il.Emit(CilOperation.Leave, target);
        return new(CilExceptionRegionKind.Catch, start, handler - start, handler, il.Count - handler, TypeKey, null);
    }

    private static void End(Il il)
    {
        il.Label("End");
        il.Emit(CilOperation.LoadInt32, 0);
        il.Emit(CilOperation.Return);
    }

    private static StructuredExceptionRegionDraft[] Regions(StructuredSequenceDraft body) =>
        [.. Walk(body).OfType<StructuredExceptionRegionDraft>()];

    private static IEnumerable<int> Blocks(StructuredSequenceDraft body) => Walk(body).SelectMany(IEnumerable<int> (region) => region switch
    {
        StructuredBlockDraft block => [block.Block.Index],
        StructuredIfDraft conditional => [conditional.ConditionBlock.Index],
        _ => [],
    });

    private static IEnumerable<StructuredRegionDraft> Walk(StructuredSequenceDraft body)
    {
        foreach (var region in body.Regions)
        {
            yield return region;
            var parts = region is StructuredExceptionRegionDraft { Group: var group }
                ? group.ProtectedParts.OfType<StructuredExceptionCodeDraft>().Select(part => part.Body)
                    .Concat(group.Clauses.Select(clause => clause.HandlerBody))
                    .Concat(group.NormalContinuations.Select(continuation => continuation.Body))
                : Enumerable.Range(0, StructuredDraftBodies.Count(region)).Select(index => StructuredDraftBodies.Body(region, index));
            foreach (var inner in parts.SelectMany(Walk)) yield return inner;
        }
    }
}
