// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Methods.LazyFrames;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;
using static LazyFrames.LazyFrameFixtures;

// A method enters its root frame lazily when some path from entry to a return has no safepoint with a live root; a
// protected block enters it before it begins when a handler, or the code a handler flows into, reaches one.
public sealed class LazyRootFramePlannerTests
{
    private readonly ILazyRootFramePlanner _planner = LazyRootFramePlannerFactory.Create(
        new RootClearElisionPlanner(new StructuredBlockPredecessorReader(), new DeferredRootSelector()), new FallbackPublicationClassifier());

    [Fact]
    public void RejectsMissingInputs()
    {
        var sites = new PublicationSiteReader(new RootClearElisionPlanner(new StructuredBlockPredecessorReader(), new DeferredRootSelector()),
            new FallbackPublicationClassifier(), new DeferredRootSelector());
        var returns = new UnpublishedReturnFinder();
        var reach = new PublicationReachReader();
        var loops = new EntryLoopSelector();
        var entered = new EnteredFrameAnalyzer();
        Assert.Throws<ArgumentNullException>(() => new LazyRootFramePlanner(null!, returns, reach, loops, entered));
        Assert.Throws<ArgumentNullException>(() => new LazyRootFramePlanner(sites, null!, reach, loops, entered));
        Assert.Throws<ArgumentNullException>(() => new LazyRootFramePlanner(sites, returns, null!, loops, entered));
        Assert.Throws<ArgumentNullException>(() => new LazyRootFramePlanner(sites, returns, reach, null!, entered));
        Assert.Throws<ArgumentNullException>(() => new LazyRootFramePlanner(sites, returns, reach, loops, null!));
        Assert.Throws<ArgumentNullException>(() => _planner.Plan(null!, CreateMethodEmissionContext()));
        Assert.Throws<ArgumentNullException>(() => _planner.Plan(Branching(), null!));
    }

    // Entry (offset 0) branches to a block that publishes at offset 1 and returns, or to one that returns at once.
    [Fact]
    public void APathThatPublishesNothingMakesTheFrameLazy()
    {
        var plan = _planner.Plan(Branching(), Context(1));
        Assert.NotNull(plan);
        Assert.Empty(plan.EagerGroups);
    }

    // A value frame that one side of a branch enters leaves the root frame lazy. It does not where the root frame goes with
    // it, or where an authoritative variable lives in that frame on its side: its register is what it held before.
    [Theory]
    [InlineData(false, new int[0], new[] { 0 }, true)]
    [InlineData(false, new[] { 0 }, new int[0], true)]
    [InlineData(false, new[] { 1 }, new[] { 0 }, true)]
    [InlineData(false, new[] { 0 }, new[] { 0 }, false)]
    [InlineData(true, new int[0], new int[0], false)]
    public void AValueFrameOnOneSideLeavesTheRootFrameLazy(bool withRoots, int[] inTheFrame, int[] authoritative, bool lazy)
    {
        var plan = new TerminalBranchValueFramePlan(new(new(0), StructuredBlockRole.Owner), StructuredSequence.Empty,
            StructuredSequence.Empty, true, [.. inTheFrame])
        { DefersRootFrame = withRoots };
        var context = Context(1);
        context = context with
        {
            TerminalBranchValueFramePlacement = new(plan, context.ValueLayout),
            AuthoritativeRootSlots = authoritative.ToImmutableDictionary(static local => new RootSource(RootSourceKind.Local, local), static _ => 0),
        };

        Assert.Equal(lazy, _planner.Plan(Branching(), context) is not null);

        // A parameter never lives in that frame, whatever local has its number there.
        var parameters = context with
        {
            AuthoritativeRootSlots = authoritative.ToImmutableDictionary(static index => new RootSource(RootSourceKind.Argument, index), static _ => 0),
        };
        Assert.Equal(!withRoots, _planner.Plan(Branching(), parameters) is not null);
    }

    [Fact]
    public void EveryPathPublishingKeepsTheFrameOnEntry() => Assert.Null(_planner.Plan(Branching(), Context(0)));

    // A point that collects only by throwing to a handler leaves a deferrable root unpublished in a frame that starts
    // zeroed, so it publishes nothing and the frame stays lazy though every path passes it.
    [Fact]
    public void APointThatLeavesItsRootsUnpublishedKeepsTheFrameLazy()
    {
        var context = Context(0);
        context = context with
        {
            RootMap = context.RootMap with
            {
                Safepoints = context.RootMap.Safepoints.SetItem(0, new(0, [Root], []) { Deferrable = [Root] }),
            },
        };
        var plan = _planner.Plan(Branching(), context);
        Assert.NotNull(plan);
        Assert.Empty(plan.Entered);
    }

    // A throw is a block's exit, not one of its instructions; a safepoint there publishes in that block.
    [Fact]
    public void ASafepointAtABlocksExitPublishesInThatBlock()
    {
        var method = Branching(new StructuredTerminalExit(I(3, CilOperation.Throw)));
        Assert.NotNull(_planner.Plan(method, Context(3)));
        Assert.Null(_planner.Plan(method with
        {
            Blocks = method.Blocks.SetItem(new(2), Block(2, 2, [I(2, CilOperation.Nop)],
            new StructuredTerminalExit(I(4, CilOperation.Throw))))
        }, Context(4)));
    }

    [Fact]
    public void WhatReadsTheFrameOtherwiseKeepsItOnEntry()
    {
        var method = Branching();
        Assert.Null(_planner.Plan(method, Context(1) with { RootMap = new(EntryKey, [], []) }));
        Assert.Null(_planner.Plan(method, Context(1) with { FilterEnvironment = new FilterEnvironmentLayout(16, 1, 0, []) }));
        Assert.Null(_planner.Plan(method, Context(1) with { IsFilterFunclet = true }));
        Assert.Null(_planner.Plan(method, Context(9)));
        Assert.Null(_planner.Plan(method with { Blocks = [] }, Context(1)));
    }

    // Group 0's handler (block 3) publishes; group 1's (block 4) returns at once.
    [Fact]
    public void ABlockWhoseHandlerPublishesEntersTheFrameFirst()
    {
        var method = Branching();
        var blocks = method.Blocks
            .Add(new(3), Block(3, 5, [I(5, CilOperation.Call)], new StructuredTerminalExit(I(6, CilOperation.Return))))
            .Add(new(4), Block(4, 7, [I(7, CilOperation.Nop)], new StructuredTerminalExit(I(8, CilOperation.Return))));
        method = method with
        {
            Blocks = blocks,
            ExceptionGroups = ImmutableDictionary<StructuredExceptionGroupId, StructuredExceptionGroup>.Empty
                .Add(new(0), Group(0, new(3)))
                .Add(new(1), Group(1, new(4))),
        };

        var plan = _planner.Plan(method, Context(5));

        Assert.NotNull(plan);
        Assert.Equal([new StructuredExceptionGroupId(0)], plan.EagerGroups);
    }

    // Block 1 is the protected entry of two groups whose handlers both publish, so both groups are eager. The frame is
    // known to be entered only in the handlers: block 1 follows the method's entry, which does not enter it.
    [Fact]
    public void EachGroupABlockEntersIsEagerOnlyWhenItsHandlerPublishes()
    {
        var method = Branching();
        var blocks = method.Blocks
            .Add(new(3), Block(3, 5, [I(5, CilOperation.Call)], new StructuredTerminalExit(I(6, CilOperation.Return))))
            .Add(new(4), Block(4, 7, [I(7, CilOperation.Call)], new StructuredTerminalExit(I(8, CilOperation.Return))));
        method = method with
        {
            Blocks = blocks,
            ExceptionGroups = ImmutableDictionary<StructuredExceptionGroupId, StructuredExceptionGroup>.Empty
                .Add(new(0), Group(0, new(3)) with { ProtectedBlocks = [new(1)] })
                .Add(new(1), Group(1, new(4)) with { ProtectedBlocks = [new(1)] }),
        };

        var plan = _planner.Plan(method, Context(false, 5, 7));

        Assert.NotNull(plan);
        Assert.Equal([new StructuredExceptionGroupId(0), new StructuredExceptionGroupId(1)], plan.EagerGroups.OrderBy(static id => id.Value));
        Assert.Equal([5, 6, 7, 8], plan.Entered.Order());

        // With the second handler publishing nothing, its group stays lazy: block 1 starts unentered, and the frame is
        // entered only in the publishing handler.
        var mixed = method with
        {
            Blocks = blocks.SetItem(new(4), Block(4, 7, [I(7, CilOperation.Nop)], new StructuredTerminalExit(I(8, CilOperation.Return)))),
        };
        var mixedPlan = _planner.Plan(mixed, Context(false, 5));

        Assert.NotNull(mixedPlan);
        Assert.Equal([new StructuredExceptionGroupId(0)], mixedPlan.EagerGroups);
        Assert.Equal([5, 6], mixedPlan.Entered.Order());
    }

    // A handler block two groups share starts entered only when every group it handles is eager: with its call a
    // safepoint that publishes, both are and the frame is entered in it; with nothing published there, neither is.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AHandlerTwoGroupsShareIsEnteredOnlyWhenBothAreEager(bool publishes)
    {
        var method = Branching();
        var shared = method with
        {
            Blocks = method.Blocks.Add(new(3), Block(3, 5, [I(5, CilOperation.Call)],
                new StructuredTerminalExit(I(6, CilOperation.Return)))),
            ExceptionGroups = ImmutableDictionary<StructuredExceptionGroupId, StructuredExceptionGroup>.Empty
                .Add(new(0), Group(0, new(3)) with { ProtectedBlocks = [new(1)] })
                .Add(new(1), Group(1, new(3)) with { ProtectedBlocks = [new(2)] }),
        };

        var plan = _planner.Plan(shared, publishes ? Context(false, 1, 5) : Context(false, 1));

        Assert.NotNull(plan);
        Assert.Equal(publishes ? 2 : 0, plan.EagerGroups.Count);
        Assert.Equal(publishes, plan.Entered.Contains(5));
    }

    // Block 0 -> 1 (publishes at 1, then 2) -> 3 (4), or 0 -> 2 (3): after the publication, and in the block only it
    // reaches, the frame is entered on every path; at entry, at the publication and on the other path it is not.
    [Fact]
    public void TheFrameIsEnteredAfterAPublicationOnEveryPathFromIt()
    {
        var condition = new StructuredCondition(0, CilOperation.BranchIfTrue, 0, CliValueKind.I4, null);
        var blocks = ImmutableDictionary<StructuredBlockId, StructuredBlockDefinition>.Empty
            .Add(new(0), Block(0, 0, [I(0, CilOperation.LoadInt32)], new StructuredConditionalExit(condition, new(1), new(2))))
            .Add(new(1), Block(1, 1, [I(1, CilOperation.Call), I(2, CilOperation.Nop)], new StructuredFallthroughExit(new(3))))
            .Add(new(2), Block(2, 3, [I(3, CilOperation.Nop)], new StructuredTerminalExit(I(10, CilOperation.Return))))
            .Add(new(3), Block(3, 4, [I(4, CilOperation.Nop)], new StructuredTerminalExit(I(11, CilOperation.Return))));
        var method = Branching() with { Blocks = blocks };

        var plan = _planner.Plan(method, Context(1));

        Assert.NotNull(plan);
        Assert.Equal([2, 4, 11], plan.Entered.Order());
    }

    // A safepoint that publishes only on an allocation's fallback enters the frame itself there, so one on every path
    // leaves the frame lazy and entered on no path.
    [Fact]
    public void AFallbackPublicationOnEveryPathKeepsTheFrameLazy()
    {
        var planner = LazyRootFramePlannerFactory.Create(new RootClearElisionPlanner(new StructuredBlockPredecessorReader(), new DeferredRootSelector()),
            new Fallbacks([0]));

        var plan = planner.Plan(Branching(), Context(0));

        Assert.NotNull(plan);
        Assert.Empty(plan.Entered);
        Assert.Null(_planner.Plan(Branching(), Context(0)));
    }

    // A method with a protected block elsewhere (block 2, handler 3): block 1 allocates inline at 1 and calls at 2. The
    // allocation publishes only on its fallback, so the fast path reaches the call with the frame not entered, and the
    // call must test and enter it: offset 2 is not entered, the return after the call is.
    [Fact]
    public void AnInlineAllocationOutsideTheProtectedBlocksDoesNotEnterTheFrameOnEveryPath()
    {
        var condition = new StructuredCondition(0, CilOperation.BranchIfTrue, 0, CliValueKind.I4, null);
        var blocks = ImmutableDictionary<StructuredBlockId, StructuredBlockDefinition>.Empty
            .Add(new(0), Block(0, 0, [I(0, CilOperation.LoadInt32)], new StructuredConditionalExit(condition, new(1), new(2))))
            .Add(new(1), Block(1, 1, [I(1, CilOperation.NewObject), I(2, CilOperation.Call)],
                new StructuredTerminalExit(I(10, CilOperation.Return))))
            .Add(new(2), Block(2, 3, [I(3, CilOperation.Nop)], new StructuredTerminalExit(I(11, CilOperation.Return))))
            .Add(new(3), Block(3, 5, [I(5, CilOperation.Nop)], new StructuredTerminalExit(I(6, CilOperation.Return))));
        var method = Branching() with
        {
            Blocks = blocks,
            ExceptionGroups = ImmutableDictionary<StructuredExceptionGroupId, StructuredExceptionGroup>.Empty
                .Add(new(0), Group(0, new(3)) with { ProtectedBlocks = [new(2)] }),
        };

        var plan = _planner.Plan(method, Context(conditionalAllocations: true, 1, 2));

        Assert.NotNull(plan);
        Assert.DoesNotContain(2, plan.Entered);
        Assert.Contains(10, plan.Entered);
        Assert.Empty(plan.EagerGroups);
    }

    // Group 0's handler (block 3) allocates inline at 5: its fallback may enter the frame inside the handler's code, so
    // the protected block enters it before it begins, though no path through the allocation has to enter it.
    [Fact]
    public void AHandlerThatMayEnterTheFrameOnAnAllocationsFallbackMakesItsBlockEager()
    {
        var method = Branching();
        method = method with
        {
            Blocks = method.Blocks.Add(new(3),
                Block(3, 5, [I(5, CilOperation.NewObject)], new StructuredTerminalExit(I(6, CilOperation.Return)))),
            ExceptionGroups = ImmutableDictionary<StructuredExceptionGroupId, StructuredExceptionGroup>.Empty
                .Add(new(0), Group(0, new(3)) with { ProtectedBlocks = [new(1)] }),
        };

        var plan = _planner.Plan(method, Context(conditionalAllocations: true, 1, 5));

        Assert.NotNull(plan);
        Assert.Equal([new StructuredExceptionGroupId(0)], plan.EagerGroups);
    }

    // Entry 0 -> 2 (publishes at 2, returns at 11) or 3 -> 1 (returns at 10): block 1 is analyzed before block 3, its
    // only predecessor, is known unentered, so it is analyzed again and ends unentered too.
    [Fact]
    public void ABlockReachedThroughALaterBlockIsLoweredAgain()
    {
        var blocks = ImmutableDictionary<StructuredBlockId, StructuredBlockDefinition>.Empty
            .Add(new(0), Block(0, 0, [I(0, CilOperation.LoadInt32)], new StructuredConditionalExit(Condition(0), new(3), new(2))))
            .Add(new(1), Block(1, 1, [I(1, CilOperation.Nop)], new StructuredTerminalExit(I(10, CilOperation.Return))))
            .Add(new(2), Block(2, 2, [I(2, CilOperation.Call)], new StructuredTerminalExit(I(11, CilOperation.Return))))
            .Add(new(3), Block(3, 3, [I(3, CilOperation.Nop)], new StructuredFallthroughExit(new(1))));

        var plan = _planner.Plan(Branching() with { Blocks = blocks }, Context(2));

        Assert.NotNull(plan);
        Assert.Equal([11], plan.Entered.Order());
    }

    // Group 0's handler (block 3) lies in group 1's protected block, whose handler (block 4) publishes: a throw in group
    // 0's handler reaches it, so group 0 enters the frame before it begins as group 1 does.
    [Fact]
    public void AHandlerInsideAnotherProtectedBlockReachesThatBlocksHandler()
    {
        var method = Branching();
        method = method with
        {
            Blocks = method.Blocks
                .Add(new(3), Block(3, 5, [I(5, CilOperation.Nop)], new StructuredTerminalExit(I(6, CilOperation.Return))))
                .Add(new(4), Block(4, 7, [I(7, CilOperation.Call)], new StructuredTerminalExit(I(8, CilOperation.Return)))),
            ExceptionGroups = ImmutableDictionary<StructuredExceptionGroupId, StructuredExceptionGroup>.Empty
                .Add(new(0), Group(0, new(3)) with { ProtectedBlocks = [new(1)] })
                .Add(new(1), Group(1, new(4)) with { ProtectedBlocks = [new(3)] }),
        };

        var plan = _planner.Plan(method, Context(7));

        Assert.NotNull(plan);
        Assert.Equal([new StructuredExceptionGroupId(0), new StructuredExceptionGroupId(1)], plan.EagerGroups.OrderBy(static id => id.Value));
    }

    // Entry 0 -> loop header 1 or 4 (returns at 11); header 1 -> body 2 (calls at 2, back at 5) or 3 (returns at 10). The
    // call on the loop's cycle makes the loop enter the frame before it begins: the loop and what follows it are
    // entered, while the entry and the path that skips the loop are not.
    [Fact]
    public void ALoopWhoseCyclePublishesEntersTheFrameBeforeItBegins()
    {
        var (method, loop) = Looping();

        var plan = _planner.Plan(method, Context(2));

        Assert.NotNull(plan);
        Assert.Equal([loop], plan.EntryLoops);
        Assert.Equal([1, 2, 3, 5, 10], plan.Entered.Order());
    }

    // The body's call (at 6) breaks out of the loop: it runs on no pass after the first, so the loop stays lazy and the
    // call enters the frame itself.
    [Fact]
    public void APublicationThatLeavesTheLoopKeepsItLazy()
    {
        var (method, _) = Looping();
        var breaking = new StructuredLoop(Occurrence(1), true,
            new StructuredSequence([new StructuredIf(Occurrence(2),
                new StructuredSequence([new StructuredCode(Occurrence(6)), new StructuredLoopBreak()]), StructuredSequence.Empty)]),
            StructuredSequence.Empty, StructuredSequence.Empty);
        method = method with
        {
            Blocks = method.Blocks
                .SetItem(new(2), Block(2, 2, [I(2, CilOperation.LoadInt32)], new StructuredConditionalExit(Condition(2), new(6), new(1))))
                .Add(new(6), Block(6, 6, [I(6, CilOperation.Call)], new StructuredBranchExit(7, new(3)))),
            Body = Within(breaking),
        };

        var plan = _planner.Plan(method, Context(6));

        Assert.NotNull(plan);
        Assert.Empty(plan.EntryLoops);
        Assert.Equal([7], plan.Entered.Order());
    }

    // Every path into the loop has already published (block 7's call at 8), so the loop needs no entry of its own, and
    // is entered throughout as before.
    [Fact]
    public void ALoopEveryPathReachesEnteredNeedsNoEntry()
    {
        var (method, loop) = Looping();
        method = method with
        {
            Blocks = method.Blocks
                .SetItem(new(0), Block(0, 0, [I(0, CilOperation.LoadInt32)], new StructuredConditionalExit(Condition(0), new(7), new(4))))
                .Add(new(7), Block(7, 8, [I(8, CilOperation.Call)], new StructuredFallthroughExit(new(1)))),
            Body = Within(new StructuredCode(Occurrence(7)), loop),
        };

        var plan = _planner.Plan(method, Context(false, 8, 2));

        Assert.NotNull(plan);
        Assert.Empty(plan.EntryLoops);
        Assert.Equal([1, 2, 3, 5, 10], plan.Entered.Order());
    }

    // The loop starts the method: its header's only predecessor is in the loop, but the caller reaches it with no frame.
    [Fact]
    public void ALoopThatStartsTheMethodEntersTheFrame()
    {
        var (method, loop) = Looping();
        method = method with { EntryBlock = new(1), Blocks = method.Blocks.Remove(new(0)).Remove(new(4)), Body = new StructuredSequence([loop]) };

        var plan = _planner.Plan(method, Context(2));

        Assert.NotNull(plan);
        Assert.Equal([loop], plan.EntryLoops);
        Assert.Equal([1, 2, 3, 5, 10], plan.Entered.Order());
    }

    // An inner loop (header 2, body 6 calling at 6) inside an outer one (header 1, latch 7): the outer loop enters the
    // frame, so the inner one runs entered.
    [Fact]
    public void OnlyTheOutermostLoopEntersTheFrame()
    {
        var (method, _) = Looping();
        var inner = new StructuredLoop(Occurrence(2), true, new StructuredSequence([new StructuredCode(Occurrence(6))]),
            StructuredSequence.Empty, StructuredSequence.Empty);
        var outer = new StructuredLoop(Occurrence(1), true, new StructuredSequence([inner, new StructuredCode(Occurrence(7))]),
            StructuredSequence.Empty, StructuredSequence.Empty);
        method = method with
        {
            Blocks = method.Blocks
                .SetItem(new(2), Block(2, 2, [I(2, CilOperation.LoadInt32)], new StructuredConditionalExit(Condition(2), new(6), new(7))))
                .Add(new(6), Block(6, 6, [I(6, CilOperation.Call)], new StructuredBranchExit(7, new(2))))
                .Add(new(7), Block(7, 8, [I(8, CilOperation.Nop)], new StructuredBranchExit(9, new(1)))),
            Body = Within(outer),
        };

        var plan = _planner.Plan(method, Context(6));

        Assert.NotNull(plan);
        Assert.Equal([outer], plan.EntryLoops);
        Assert.Equal([1, 2, 3, 6, 7, 8, 9, 10], plan.Entered.Order());
    }

    // The body block also occurs after the loop, so the entry before the loop would not run before every occurrence
    // of it: the loop stays lazy.
    [Fact]
    public void ALoopSharingABlockWithCodeOutsideItStaysLazy()
    {
        var (method, loop) = Looping();
        method = method with { Body = Within(loop, new StructuredCode(Occurrence(2))) };

        var plan = _planner.Plan(method, Context(2));

        Assert.NotNull(plan);
        Assert.Empty(plan.EntryLoops);
        Assert.Equal([5], plan.Entered.Order());
    }

    // A protected block inside the loop (block 2, whose handler 8 leaves the loop and publishes nothing on its way out):
    // the handler starts entered, since the block saved the frame the loop entered and its landing pad restores it,
    // though its group is not eager.
    [Fact]
    public void AHandlerInsideAnEntryLoopStartsEntered()
    {
        var (method, _) = Looping();
        var group = Group(0, new(8)) with { ProtectedBlocks = [new(2)], TryOffset = 2 };
        group = group with
        {
            ProtectedParts = [new StructuredExceptionCode(new StructuredSequence([new StructuredCode(Occurrence(2))]))],
            Clauses = [group.Clauses[0] with { HandlerBody = new StructuredSequence([new StructuredCode(Occurrence(8))]) }],
        };
        var protectedLoop = new StructuredLoop(Occurrence(1), true,
            new StructuredSequence([new StructuredExceptionRegion(new(0), null)]), StructuredSequence.Empty, StructuredSequence.Empty);
        method = method with
        {
            Blocks = method.Blocks.Add(new(8), Block(8, 12, [I(12, CilOperation.Nop)], new StructuredBranchExit(13, new(3)))),
            ExceptionGroups = ImmutableDictionary<StructuredExceptionGroupId, StructuredExceptionGroup>.Empty.Add(new(0), group),
            Body = Within(protectedLoop),
        };

        var plan = _planner.Plan(method, Context(2));

        Assert.NotNull(plan);
        Assert.Empty(plan.EagerGroups);
        Assert.Equal([protectedLoop], plan.EntryLoops);
        Assert.Equal([1, 2, 3, 5, 10, 12, 13], plan.Entered.Order());
    }

    // Looping's blocks and its loop: entry 0 branches to header 1 (condition at 1) or 4 (returns at 11); header 1 to body
    // 2 (calls at 2, back to 1 at 5) or 3 (returns at 10).
    // Nested protected blocks whose handlers flow out through every try around them cost the planner work in
    // proportion to the method, however deep: twice the depth allocates about twice as much. A search forward from
    // each group's handlers, following every handler around each block it met, made it quadratic.
    [Fact]
    public void DoublingTheNestingDepthAboutDoublesThePlannersWork()
    {
        Allocated(16);
        var shallow = Allocated(300);
        var deep = Allocated(600);

        Assert.InRange((double)deep / shallow, 1.5, 2.5);

        long Allocated(int depth)
        {
            var method = Nested(depth);
            var context = Context(depth);
            var before = GC.GetAllocatedBytesForCurrentThread();
            var plan = _planner.Plan(method, context);
            var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.NotNull(plan);
            Assert.Empty(plan.EagerGroups);
            return allocated;
        }
    }

    // Entry (offset 0) branches to try 0's first block or to the return. Try k (outermost 0) begins with block T(k);
    // T(k) falls into T(k + 1), and the innermost, T(d - 1), calls at offset d, which publishes, and falls into C(d - 1).
    // C(k), the code after group k + 1 inside try k, falls into C(k - 1), and C(0) into the return. Group k protects
    // T(k..d - 1) and C(k..d - 1); its handler H(k) falls into C(k - 1), H(0) into the return. No handler reaches the
    // call, so no group enters the frame before it begins.
    private static StructuredMethod Nested(int depth)
    {
        StructuredBlockId T(int level) => new(1 + level);
        StructuredBlockId C(int level) => new(1 + depth + level);
        StructuredBlockId H(int level) => new(1 + 2 * depth + level);
        var ret = new StructuredBlockId(1 + 3 * depth);
        var blocks = ImmutableDictionary.CreateBuilder<StructuredBlockId, StructuredBlockDefinition>();
        var condition = new StructuredCondition(0, CilOperation.BranchIfTrue, 0, CliValueKind.I4, null);
        blocks.Add(new(0), Block(0, 0, [I(0, CilOperation.LoadInt32)], new StructuredConditionalExit(condition, T(0), ret)));
        for (var level = 0; level < depth; level++)
        {
            var innermost = level == depth - 1;
            blocks.Add(T(level), Block(T(level).Value, 1 + level,
                [I(1 + level, innermost ? CilOperation.Call : CilOperation.Nop)],
                new StructuredFallthroughExit(innermost ? C(level) : T(level + 1))));
            blocks.Add(C(level), Block(C(level).Value, 1 + depth + level, [I(1 + depth + level, CilOperation.Nop)],
                new StructuredFallthroughExit(level == 0 ? ret : C(level - 1))));
            blocks.Add(H(level), Block(H(level).Value, 1 + 2 * depth + level, [I(1 + 2 * depth + level, CilOperation.Nop)],
                new StructuredFallthroughExit(level == 0 ? ret : C(level - 1))));
        }
        blocks.Add(ret, Block(ret.Value, 1 + 3 * depth, [], new StructuredTerminalExit(I(1 + 3 * depth, CilOperation.Return))));
        var groups = ImmutableDictionary.CreateBuilder<StructuredExceptionGroupId, StructuredExceptionGroup>();
        for (var level = 0; level < depth; level++)
        {
            groups.Add(new(level), Group(level, H(level)) with
            {
                ProtectedBlocks = [.. Enumerable.Range(level, depth - level).SelectMany(inner => new[] { T(inner), C(inner) })],
            });
        }
        var definition = new MethodDefinitionModel(EntryKey, TypeKey, "Run", true, MethodSignatureModel.Create(CliValueKind.Void), 1);
        return new(new(definition, null, 1, [], [], []), new(0), blocks.ToImmutable(), StructuredSequence.Empty, [],
            groups.ToImmutable(), []);
    }
}
