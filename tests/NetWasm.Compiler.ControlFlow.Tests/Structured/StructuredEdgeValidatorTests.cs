// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using New = NetWasm.Compiler.ControlFlow.Structured;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;

namespace NetWasm.Compiler.ControlFlow.Tests.Structured;

// Each structure keeps its blocks' edges, as emission runs it; the same structure with an edge dropped or crossed
// fails, naming the block and where it goes instead.
public sealed class StructuredEdgeValidatorTests
{
    private static readonly New.StructuredMethodHeader Header =
        Structurize(Body(CliValueKind.Void, 0, [], I(0, CilOperation.Return))).Header;

    [Fact]
    public void ASequenceGoesFromEachBlockToTheNext()
    {
        Validate(Method(Seq(Code(0), Code(1), Code(2)), Fall(1), Jump(2), Ret()));

        var failure = Reject(Method(Seq(Code(0), Code(2), Code(1)), Fall(1), Jump(2), Ret()));
        Assert.Contains("block 0 reaches block 2 instead of block 1", failure, StringComparison.Ordinal);
        Assert.Contains("block 1 reaches nothing instead of block 2", failure, StringComparison.Ordinal);
    }

    // An if's true arm runs when its condition holds, which for brfalse is when the branch is not taken.
    [Theory]
    [InlineData(CilOperation.BranchIfTrue, true)]
    [InlineData(CilOperation.BranchIfFalse, false)]
    public void AnIfsArmsAreItsConditionsTargets(CilOperation operation, bool armIsTrue)
    {
        var arm = Seq(Code(1));
        var conditional = armIsTrue
            ? new New.StructuredIf(Occurrence(0), New.StructuredSequence.Empty, arm)
            : new New.StructuredIf(Occurrence(0), arm, New.StructuredSequence.Empty);
        Validate(Method(Seq(conditional, Code(2)), Test(2, 1, operation), Fall(2), Ret()));

        var swapped = armIsTrue
            ? new New.StructuredIf(Occurrence(0), arm, New.StructuredSequence.Empty)
            : new New.StructuredIf(Occurrence(0), New.StructuredSequence.Empty, arm);
        Assert.Contains("block 0 when its condition holds reaches", Reject(Method(Seq(swapped, Code(2)),
            Test(2, 1, operation), Fall(2), Ret())), StringComparison.Ordinal);
    }

    // A conditional loop: its test continues into the body or leaves through the exit body; the body goes on to the
    // continue body and that back to the test; break leaves past the exit body, continue in the body runs the
    // continue body.
    [Fact]
    public void ALoopTestsAtItsStartAndBreaksPastItsExitBody()
    {
        // 0: test (taken 1: body, else 4: exit body); 1: test (taken 2: break, else 3: continue); 3: continue body
        // back to 0; 4: exit body to 5; 2 and 5 return.
        var loop = new New.StructuredLoop(Occurrence(0), true,
            Seq(new New.StructuredIf(Occurrence(1), Seq(new New.StructuredLoopBreak()), Seq(new New.StructuredLoopContinue()))),
            Seq(Code(3)),
            Seq(Code(4)));
        var method = Method(Seq(loop, Code(5), Code(2)), Test(1, 4), Test(5, 3), Ret(), Jump(0), Fall(5), Ret());
        Validate(method);

        Assert.Contains("block 1 when its condition holds reaches block 5 instead of block 2", Reject(method with
        {
            Blocks = method.Blocks.SetItem(new(1), Block(1, Test(2, 3))),
        }), StringComparison.Ordinal);
        // Continuing when the test fails runs the body on the false arm.
        Validate(method with
        {
            Body = Seq(loop with { ContinueWhenConditionTrue = false }, Code(5), Code(2)),
            Blocks = method.Blocks.SetItem(new(0), Block(0, Test(4, 1))),
        });
    }

    // An unconditional loop starts at its body; a loop without code starts nowhere.
    [Fact]
    public void AnUnconditionalLoopStartsAtItsBody()
    {
        var loop = new New.StructuredLoop(null, false, Seq(Code(0)), New.StructuredSequence.Empty, New.StructuredSequence.Empty);
        Validate(Method(Seq(loop), Jump(0)));

        var empty = new New.StructuredLoop(null, false, New.StructuredSequence.Empty, New.StructuredSequence.Empty,
            New.StructuredSequence.Empty);
        Assert.Contains("block 0 reaches nothing instead of block 1",
            Reject(Method(Seq(Code(0), empty, Code(1)), Fall(1), Ret())), StringComparison.Ordinal);
    }

    // A post-test loop runs its body, then tests: continuing runs the continue body and the body again.
    [Fact]
    public void APostTestLoopTestsAfterItsBody()
    {
        var loop = new New.StructuredPostTestLoop(Seq(Code(0)), Occurrence(1), true,
            Seq(Code(2)), New.StructuredSequence.Empty);
        Validate(Method(Seq(loop, Code(3)), Fall(1), Test(2, 3), Jump(0), Ret()));
        Validate(Method(Seq(loop with { ContinueWhenConditionTrue = false }, Code(3)), Fall(1), Test(3, 2), Jump(0), Ret()));
        // A continue in the body starts it again.
        var restart = new New.StructuredPostTestLoop(
            Seq(new New.StructuredIf(Occurrence(0), Seq(new New.StructuredLoopContinue()), New.StructuredSequence.Empty)),
            Occurrence(1), true, New.StructuredSequence.Empty, New.StructuredSequence.Empty);
        Validate(Method(Seq(restart, Code(2)), Test(0, 1), Test(0, 2), Ret()));
    }

    // A labeled block's label goes to what follows it, and a labeled loop's to its body's start.
    [Fact]
    public void LabelsGoWhereTheirRegionsSay()
    {
        var method = Method(
            Seq(
                new New.StructuredLabeledBlock(new(2), Seq(
                    new New.StructuredLabeledLoop(new(0), Seq(
                        Code(0),
                        new New.StructuredIf(Occurrence(1),
                            Seq(new New.StructuredLabelBranch(new(0))),
                            Seq(new New.StructuredLabelBranch(new(2)))))))),
                Code(2)),
            Fall(1), Test(0, 2), Ret());
        Validate(method);

        Assert.Contains("block 1 when its condition holds reaches block 0 instead of block 2",
            Reject(method with { Blocks = method.Blocks.SetItem(new(1), Block(1, Test(0, 2, CilOperation.BranchIfFalse))) }),
            StringComparison.Ordinal);
        // A labeled loop whose body starts by branching to its own label has no start.
        var spin = new New.StructuredLabeledLoop(new(5), Seq(new New.StructuredLabelBranch(new(5))));
        Assert.Contains("block 0 reaches nothing", Reject(Method(Seq(Code(0), spin), Fall(1))), StringComparison.Ordinal);
    }

    // A switch's table reaches the blocks its decoded cases leave the chain for.
    [Fact]
    public void ASwitchReachesItsCasesTargets()
    {
        New.StructuredMethod Switch(int @case) => Method(
            Seq(
                new New.StructuredLabeledBlock(new(3), Seq(
                    new New.StructuredLabeledBlock(new(2), Seq(
                        new New.StructuredSwitch(Occurrence(0), [Occurrence(1)], [new(@case)], new(3)))),
                    Code(2))),
                Code(3)),
            Test(2, 1), Fall(3), Jump(3), Ret());
        Validate(Switch(2));

        Assert.Contains("switch at block 0 reaches [3] instead of [2, 3]", Reject(Switch(3)), StringComparison.Ordinal);
        Assert.Contains("switch at block 0 reaches [3, nothing] instead of [2, 3]", Reject(Switch(7)),
            StringComparison.Ordinal);
    }

    // A dispatcher block sets the counter and loops; an exit's body runs, and its end dispatches again on a block
    // the counter names or leaves the dispatcher.
    [Fact]
    public void ADispatcherRoutesThroughItsCounter()
    {
        // 0: test (taken 1, else 2: an exit); 1: back to 0; exit 3: block 3 continues the dispatcher at 0.
        var dispatcher = new New.StructuredDispatcher(new(0),
            [new(Occurrence(0), new(1), new(2)), new(Occurrence(1), new(0), null)],
            [
                new(new(2), New.StructuredSequence.Empty),
                new(new(3), Seq(Code(3), new New.StructuredDispatcherContinue(new(0)))),
            ]);
        var method = Method(Seq(dispatcher, Code(2)), Test(1, 2), Fall(0), Ret(), Fall(0));
        Validate(method);

        Assert.Contains("block 1 reaches block 2 instead of block 0",
            Reject(method with
            {
                Body = Seq(dispatcher with
                {
                    Blocks = [new(Occurrence(0), new(1), new(2)), new(Occurrence(1), new(2), null)],
                }, Code(2)),
            }), StringComparison.Ordinal);
        // A block without a successor in the dispatcher reaches nothing; a duplicate exit is never selected.
        Assert.Contains("block 1 reaches nothing instead of block 0",
            Reject(method with
            {
                Body = Seq(dispatcher with
                {
                    Blocks = [new(Occurrence(0), new(1), new(2)), new(Occurrence(1), null, null)],
                    Exits = [.. dispatcher.Exits, new(new(2), Seq(Code(3)))],
                }, Code(2)),
            }), StringComparison.Ordinal);
    }

    // An inner dispatcher's exit leaves the counter on its target, which the outer dispatcher's redispatch takes.
    [Fact]
    public void AnInnerDispatchersExitRedispatchesInTheOuterOne()
    {
        var inner = new New.StructuredDispatcher(new(1),
            [new(Occurrence(1), new(0), null)],
            [new(new(0), New.StructuredSequence.Empty)]);
        var outer = new New.StructuredDispatcher(new(2),
            [new(Occurrence(0), null, null), new(Occurrence(2), new(1), null)],
            [new(new(1), Seq(inner))]);
        Validate(Method(Seq(outer), Ret(), Fall(0), Fall(1)));
    }

    // A dispatcher without an entry block takes the counter as code before it left it: an exception region's
    // continuations set it; straight code does not.
    [Fact]
    public void ADispatcherWithoutAnEntryNeedsTheCounterSet()
    {
        var dispatcher = new New.StructuredDispatcher(null, [new(Occurrence(2), null, null)], []);
        var group = Group(0, [Continuation(0, 2)]) with { ContinuationDispatcher = dispatcher };
        Validate(Method(Seq(new New.StructuredExceptionRegion(group.Id, null), dispatcher), Leave(2), Leave(2), Ret())
            with
        { ExceptionGroups = Groups(group) });

        Assert.Contains("block 0 reaches nothing instead of block 2",
            Reject(Method(Seq(Code(0), dispatcher), Fall(2), Ret(), Ret())), StringComparison.Ordinal);
    }

    // An exception region is entered at its protected code; each continuation goes to its target: the fallthrough
    // one through what follows, the others through their bodies or the enclosing dispatcher.
    [Fact]
    public void ExceptionContinuationsReachTheirTargets()
    {
        var group = Group(0, [Continuation(0, 2), Continuation(1, 3)]);
        var method = Method(
            Seq(new New.StructuredExceptionRegion(group.Id, new(0)), Code(2), Code(3)),
            Leave(2), Leave(3), Fall(3), Ret()) with
        { ExceptionGroups = Groups(group) };
        Assert.Contains("continuation 1 of exception group 0 reaches block 2 instead of block 3", Reject(method),
            StringComparison.Ordinal);

        var bodies = group with
        {
            NormalContinuations = [Continuation(0, 2), Continuation(1, 3) with { Body = Seq(Code(3)) }],
        };
        Validate(method with
        {
            Body = Seq(new New.StructuredExceptionRegion(group.Id, new(0)), Code(2)),
            ExceptionGroups = Groups(bodies),
            Blocks = method.Blocks.SetItem(new(2), Block(2, Ret())),
        });

        // Entering the region enters its protected code.
        Assert.Contains("block 4 reaches block 0 instead of block 1", Reject(method with
        {
            Body = Seq(Code(4), new New.StructuredExceptionRegion(group.Id, new(0)), Code(2), Code(3)),
            Blocks = method.Blocks.Add(new(4), Block(4, Fall(1))),
        }), StringComparison.Ordinal);
    }

    [Fact]
    public void AContinuationMayBranchToALabelAroundItsRegion()
    {
        var group = Group(0, [Continuation(0, 2), Continuation(1, 3) with { Body = Seq(new New.StructuredLabelBranch(new(3))) }]);
        var method = Method(
            Seq(new New.StructuredLabeledBlock(new(3), Seq(new New.StructuredExceptionRegion(group.Id, new(0)), Code(2))), Code(3)),
            Leave(2), Leave(3), Ret(), Ret()) with
        { ExceptionGroups = Groups(group) };

        Validate(method);

        Assert.Contains("continuation 1 of exception group 0 reaches nothing instead of block 3", Reject(method with
        {
            Body = Seq(new New.StructuredExceptionRegion(group.Id, new(0)), Code(2), Code(3)),
        }), StringComparison.Ordinal);
    }

    // A continuation routed through the enclosing dispatcher sets its counter; without one it reaches nothing.
    [Fact]
    public void ADispatcherContinuationGoesThroughTheEnclosingDispatcher()
    {
        // 0 enters the protected block 1, whose leave goes back to 0 through the dispatcher.
        var group = Group(1, [Continuation(0, 0)], protectedBlock: 1, handlerBlock: 2);
        var region = new New.StructuredExceptionRegion(group.Id, null) { DispatcherContinuations = [new(0)] };
        var dispatcher = new New.StructuredDispatcher(new(0),
            [new(Occurrence(0), new(1), null)],
            [new(new(1), Seq(region))]);
        var method = Method(Seq(dispatcher), Fall(1), Leave(0), Leave(0)) with { ExceptionGroups = Groups(group) };
        Validate(method);

        Assert.Contains("continuation 0 of exception group 1 reaches nothing instead of block 0",
            Reject(method with { Body = Seq(region, Code(0)) }), StringComparison.Ordinal);
    }

    // A nested group's continuation its parent shares is the parent's to check; the others run on to the parent's next
    // protected part. Handlers and filters end nowhere.
    [Fact]
    public void NestedGroupsHandOnTheContinuationsTheirParentShares()
    {
        var child = Group(1, [Continuation(0, 4), Continuation(1, 3)]) with { Parent = new(0) };
        var parent = Group(0, [Continuation(0, 4)]) with
        {
            ProtectedParts = [new New.StructuredNestedExceptionGroup(child.Id), new New.StructuredExceptionCode(Seq(Code(3)))],
            Clauses = [Clause(2) with { FilterBody = Seq(Code(5)), FilterBlock = new(5) }],
        };
        var method = Method(
            Seq(new New.StructuredExceptionRegion(parent.Id, new(0)), Code(4)),
            Leave(4), Leave(4), Leave(4), Leave(4), Ret(), Terminal(CilOperation.EndFilter)) with
        {
            ExceptionGroups = Groups(parent, child),
        };
        Validate(method);

        // A group inside itself ends the walk.
        var self = parent with { ProtectedParts = [new New.StructuredNestedExceptionGroup(parent.Id)] };
        Validate(method with { ExceptionGroups = Groups(self, child) });
    }

    // Markers outside their construct, and leaves, returns and fallthrough off the end, reach nothing or need nothing.
    [Fact]
    public void MarkersWithoutTheirConstructReachNothing()
    {
        New.StructuredRegion[] markers =
        [
            new New.StructuredLoopBreak(),
            new New.StructuredLoopContinue(),
            new New.StructuredLabelBranch(new(9)),
            new New.StructuredDispatcherContinue(new(9)),
        ];
        foreach (var marker in markers)
        {
            Assert.Contains("block 0 reaches nothing instead of block 1",
                Reject(Method(Seq(Code(0), marker, Code(1)), Fall(1), Ret())), StringComparison.Ordinal);
        }
        Validate(Method(Seq(Code(0), Code(1)), new New.StructuredFallthroughExit(null), Leave(0)));
        // Straight code whose exit is a condition must reach both targets.
        Assert.Contains("block 0 reaches block 1 instead of block 2",
            Reject(Method(Seq(Code(0), Code(1)), Test(1, 2), Ret())), StringComparison.Ordinal);
    }

    [Fact]
    public void ReportsTheFirstEightDroppedEdgesAndHowManyMore()
    {
        New.StructuredBlockExit[] exits = [.. Enumerable.Range(0, 10).Select(_ => Fall(10)), Ret()];
        var failure = Reject(Method(Seq([.. Enumerable.Range(0, 11).Select(Code)]), exits));

        Assert.Contains("'", failure, StringComparison.Ordinal);
        Assert.EndsWith("and 1 more.", failure, StringComparison.Ordinal);
    }

    [Fact]
    public void RejectsUnknownRegionsAndParts()
    {
        Assert.Throws<ArgumentNullException>(() => new New.StructuredEdgeValidator().Validate(null!));
        Assert.Contains("Unknown structured region", Assert.Throws<InvalidOperationException>(() =>
            new New.StructuredEdgeValidator().Validate(Method(Seq(new UnknownRegion())))).Message, StringComparison.Ordinal);
        var group = Group(0, []) with { ProtectedParts = [new UnknownPart()] };
        Assert.Contains("Unknown exception part", Assert.Throws<InvalidOperationException>(() =>
            new New.StructuredEdgeValidator().Validate(Method(Seq(new New.StructuredExceptionRegion(group.Id, null)))
                with
            { ExceptionGroups = Groups(group) })).Message, StringComparison.Ordinal);
    }

    private static void Validate(New.StructuredMethod method) => new New.StructuredEdgeValidator().Validate(method);

    private static string Reject(New.StructuredMethod method) =>
        Assert.Throws<InvalidOperationException>(() => Validate(method)).Message;

    private static New.StructuredMethod Method(New.StructuredSequence body, params New.StructuredBlockExit[] exits) => new(
        Header,
        new(0),
        exits.Select((exit, index) => Block(index, exit)).ToImmutableDictionary(block => block.Id),
        body,
        [],
        ImmutableDictionary<New.StructuredExceptionGroupId, New.StructuredExceptionGroup>.Empty,
        ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty);

    private static New.StructuredBlockDefinition Block(int id, New.StructuredBlockExit exit) =>
        new(new(id), id, [], [], exit) { EndOffset = id + 1 };

    private static New.StructuredSequence Seq(params New.StructuredRegion[] regions) => new([.. regions]);

    private static New.StructuredCode Code(int block) => new(Occurrence(block));

    private static New.StructuredBlockOccurrence Occurrence(int block) => new(new(block), New.StructuredBlockRole.Owner);

    private static New.StructuredFallthroughExit Fall(int target) => new(new(target));

    private static New.StructuredBranchExit Jump(int target) => new(0, new(target));

    private static New.StructuredLeaveExit Leave(int target) => new(0, new(target));

    private static New.StructuredTerminalExit Ret() => Terminal(CilOperation.Return);

    private static New.StructuredTerminalExit Terminal(CilOperation operation) => new(I(0, operation));

    private static New.StructuredConditionalExit Test(int taken, int notTaken, CilOperation operation = CilOperation.BranchIfTrue) =>
        new(new(0, operation, 0, CliValueKind.I4, null), new(taken), new(notTaken));

    // A group protecting one block with a catch handler at another.
    private static New.StructuredExceptionGroup Group(int id, ImmutableArray<New.StructuredExceptionContinuation> continuations,
        int protectedBlock = 0, int handlerBlock = 1) =>
        new(new(id), null, protectedBlock, 1, [new New.StructuredExceptionCode(Seq(Code(protectedBlock)))], [Clause(handlerBlock)],
            continuations, null, null);

    private static New.StructuredExceptionClause Clause(int handler) =>
        new(CilExceptionRegionKind.Catch, handler, 1, null, null, Seq(Code(handler)), null) { HandlerBlock = new(handler) };

    private static New.StructuredExceptionContinuation Continuation(int id, int target) =>
        new(new(id), target, new(target), New.StructuredSequence.Empty);

    private static ImmutableDictionary<New.StructuredExceptionGroupId, New.StructuredExceptionGroup> Groups(
        params New.StructuredExceptionGroup[] groups) => groups.ToImmutableDictionary(group => group.Id);

    private sealed record UnknownRegion : New.StructuredRegion;

    private sealed record UnknownPart : New.StructuredExceptionPart;
}
