// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

// Blocks 1 and 2 are the loop, 3 its throwing exit, 4 its other exit and 5 a nested group's try in 0 to 8.
public sealed class LoopCrossedPartFinderTests
{
    private readonly ExceptionGroupSource _outer = new(0, 8, []);
    private readonly ExceptionGroupSource _inner = new(5, 1, []);

    [Fact]
    public void ALoopLaidOutWithTheStepIntoANestedTryCrossesItsPart() =>
        Assert.Equal([_outer], Find(Loop([4, 5, 7]), CilOperation.Branch));

    // The condition's exit has its code laid out after the loop, up to where the loop's exits meet.
    [Fact]
    public void TheConditionsExitCrossesAPartToo() =>
        Assert.Equal([_outer], Find(Loop([]) with { ConditionExitComponent = [4, 5, 7] }, CilOperation.Branch));

    [Fact]
    public void ALoopThatEndsBeforeTheNestedTryCrossesNothing() =>
        Assert.Empty(Find(Loop([4]), CilOperation.Branch));

    [Fact]
    public void ALeaveIntoTheNextTryIsAContinuation() =>
        Assert.Empty(Find(Loop([4, 5, 7]), CilOperation.Leave));

    [Fact]
    public void ATryInsideTheLoopIsNoStepOutOfIt() =>
        Assert.Empty(Find(Loop([]) with { CoreComponent = [1, 2, 4, 5] }, CilOperation.Branch));

    // 4 comes before the outer try, so its step is the one into the outer try, not one between the outer try's parts.
    [Fact]
    public void AStepFromOutsideTheTryCrossesNoneOfItsParts() =>
        Assert.Empty(new LoopCrossedPartFinder().Find(State(Loop([4, 5, 7]), CilOperation.Branch),
            [new(new(5, 3, []), [_inner]), new(_inner, [])]));

    [Fact]
    public void AStepFromCodeTheLoopDoesNotHoldIsNotItsOwn() =>
        Assert.Empty(Find(Loop([5, 7]), CilOperation.Branch));

    private ExceptionGroupSource[] Find(LoopRegion loop, CilOperation step) =>
        [.. new LoopCrossedPartFinder().Find(State(loop, step), [new(_outer, [_inner]), new(_inner, [])])];

    private static LoopRegion Loop(ImmutableHashSet<int> after)
    {
        ImmutableHashSet<int> core = [1, 2];
        return new(1, 1, 1, 3, 3, core, core.Union(after), []);
    }

    private static ControlFlowStructuringState State(LoopRegion loop, CilOperation step)
    {
        var blocks = Enumerable.Range(0, 9).Select(index => new BasicBlock(index, index,
            [index == 4 ? I(4, step, new CilOperand.BranchTarget(5)) : I(index, CilOperation.Nop)])).ToImmutableArray();
        var predecessors = blocks.ToImmutableDictionary(block => block.Index,
            block => block.Index switch { 5 => ImmutableArray.Create(4), 4 => [2], 7 => [5], _ => [] });
        var none = blocks.ToImmutableDictionary(block => block.Index, _ => ImmutableArray<int>.Empty);
        var graph = new ControlFlowGraph(Body(CliValueKind.Void, 0, [], [.. blocks.Select(block => block.Terminator)]),
            blocks, none, predecessors, none, none, [.. blocks.Select(block => block.Index)]);
        var state = new ControlFlowStructuringState(new ValidatedControlFlowGraph(graph,
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty,
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty));
        state.LoopsByHeader.Add(loop.Header, loop);
        return state;
    }
}
