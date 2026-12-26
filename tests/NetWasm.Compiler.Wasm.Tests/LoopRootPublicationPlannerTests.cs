// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Methods.LoopRoots;
using NetWasm.Compiler.Wasm.Emission.Values;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;

public sealed class LoopRootPublicationPlannerTests
{
    private static readonly RootSource List = new(RootSourceKind.Local, 1);
    private static readonly RootSource Element = new(RootSourceKind.Local, 2);
    private static readonly RootSource Function = new(RootSourceKind.Argument, 0);
    private static readonly LoopRootPublicationPlanner Planner =
        new(new StructuredBlockPredecessorReader(), new FallbackPublicationClassifier());

    // Block 0 leads to the loop: block 1 its condition (a safepoint at 10), block 2 its body (one at 20), then block 3.
    private static StructuredMethod Loop(CilInstruction? inBody = null, StructuredBlockExit? bodyExit = null,
        ImmutableArray<StructuredRegion>? after = null)
    {
        var loop = new StructuredLoop(Occurrence(1), true, new([new StructuredCode(Occurrence(2))]),
            StructuredSequence.Empty, StructuredSequence.Empty);
        return BlockMethods.Of(
            BlockMethods.Block(0, [I(0, CilOperation.Nop)], new StructuredFallthroughExit(new(1))),
            BlockMethods.Block(1, [I(10, CilOperation.Call)], Test(11, 2, 3)),
            BlockMethods.Block(2, [I(20, CilOperation.Call), inBody ?? I(21, CilOperation.Nop)], bodyExit ?? new StructuredBranchExit(22, new(1))),
            BlockMethods.Block(3, [I(30, CilOperation.Call)], new StructuredTerminalExit(I(31, CilOperation.Return)))) with
        {
            Body = new([new StructuredCode(Occurrence(0)), loop, .. after ?? [new StructuredCode(Occurrence(3))]]),
        };
    }

    private static StructuredBlockOccurrence Occurrence(int block) => new(new(block), StructuredBlockRole.Owner);

    private static StructuredConditionalExit Test(int offset, int taken, int notTaken) =>
        new(new(offset, CilOperation.BranchIfTrue, 0, CliValueKind.I4, null), new(taken), new(notTaken));

    private static MethodEmissionContext Context(params (int Offset, RootSource[] Roots)[] points) =>
        CreateMethodEmissionContext() with
        {
            RootMap = new(EntryKey,
                ImmutableDictionary<RootSource, int>.Empty.Add(List, 0).Add(Function, 1).Add(Element, 2),
                points.ToImmutableDictionary(static point => point.Offset,
                    static point => new SafepointRootMap(point.Offset, [.. point.Roots], []))),
        };

    private static LoopRoot[] Roots(StructuredMethod method, MethodEmissionContext context) =>
        [.. Planner.Plan(method, context).SelectMany(static loop => loop.Roots)];

    // The list and the function are the same for every pass; the element is not a root at the condition.
    [Fact]
    public void WhatEveryPassPublishesUnchangedIsWrittenBeforeTheLoop()
    {
        var method = Loop();
        var context = Context((10, [List, Function]), (20, [List, Function, Element]), (30, []));

        var planned = Assert.Single(Planner.Plan(method, context));

        Assert.Same(method.Body.Regions[1], planned.Region);
        Assert.Equal([new(0, List), new(1, Function)], planned.Roots);
        Assert.Equal([new(1), new(2)], planned.Blocks.OrderBy(static block => block.Value));

        // Both safepoints then leave the two slots alone.
        var kept = context with { LoopRoots = new([planned]), RootFrameStartsZeroed = true };
        var clears = new RootClearElisionPlanner(new StructuredBlockPredecessorReader(), new DeferredRootSelector()).Plan(method, kept);
        var values = new RootValueElisionPlanner(new StructuredBlockPredecessorReader(), new DeferredRootSelector());
        var unchanged = values.Plan(method, kept with { RootClearElisions = clears });
        Assert.Equal([0, 1], unchanged[10]);
        Assert.Equal([0, 1], unchanged[20]);
        Assert.Empty(values.Plan(method, kept with { LoopRoots = LoopRootPublications.Empty, RootClearElisions = clears })[10]);
    }

    // The slot's value is proven round the loop too, not taken from the plan: here the plan is wrong, the body assigns it.
    [Fact]
    public void AVariableAssignedInTheLoopIsPublishedAgainWhateverThePlanSays()
    {
        var context = Context((10, [List]), (20, [List]));
        var planned = Assert.Single(Planner.Plan(Loop(), context));
        var method = Loop(I(21, CilOperation.StoreLocal, new CilOperand.Index(1)));

        var held = new RootValueElisionPlanner(new StructuredBlockPredecessorReader(), new DeferredRootSelector())
            .Plan(method, context with { LoopRoots = new([planned]) });

        Assert.Empty(held[10]);
        Assert.Equal([0], held[20]);
    }

    // The path into the loop has written the list's slot, so no pass does and a write before the loop would repeat it. A
    // safepoint that writes it again, as after a call that gave the slot up, keeps the write before the loop.
    [Theory]
    [InlineData(true, true, new int[0])]
    [InlineData(true, false, new[] { 0 })]
    [InlineData(false, true, new[] { 0 })]
    public void WhatNoPassWritesIsNotWrittenBeforeTheLoop(bool atCondition, bool inBody, int[] expected)
    {
        var held = ImmutableDictionary<int, RootSlotSet>.Empty;
        if (atCondition) held = held.Add(10, RootSlotSet.Of(3, [0]));
        if (inBody) held = held.Add(20, RootSlotSet.Of(3, [0]));

        var roots = Roots(Loop(), Context((10, [List]), (20, [List])) with { RootValueElisions = held });

        Assert.Equal(expected, roots.Select(static root => root.Slot));
    }

    // A slot written before the loop does not hold null in it, so a safepoint there that publishes nothing clears it.
    [Fact]
    public void ASlotWrittenBeforeTheLoopIsNotTakenToHoldNull()
    {
        var method = Loop();
        var context = Context((10, []), (20, [])) with { RootFrameStartsZeroed = true };
        var written = Assert.Single(Planner.Plan(method, Context((10, [List]), (20, [List]))));
        var clears = new RootClearElisionPlanner(new StructuredBlockPredecessorReader(), new DeferredRootSelector());

        Assert.Equal([0, 1, 2], clears.Plan(method, context)[(10, false)]);
        Assert.Equal([1, 2], clears.Plan(method, context with { LoopRoots = new([written]) })[(10, false)]);
    }

    // The slot is given up or cleared where another safepoint of a pass does not publish the variable: the element shares
    // the list's slot where the two are never roots together.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ASlotAnotherSafepointTakesIsNotKept(bool shared)
    {
        var context = Context((10, [List]), (20, shared ? [Element] : []));
        if (shared) context = context with { RootMap = context.RootMap with { Slots = context.RootMap.Slots.SetItem(Element, 0) } };

        Assert.Empty(Roots(Loop(), context));
    }

    [Theory]
    [InlineData(CilOperation.StoreLocal, 1, false)]
    [InlineData(CilOperation.StoreLocal, 2, true)]
    [InlineData(CilOperation.StoreArgument, 0, true)]
    [InlineData(CilOperation.StoreArgument, 1, true)]
    public void AVariableTheLoopAssignsIsNotKept(CilOperation store, int index, bool kept)
    {
        var roots = Roots(Loop(I(21, store, new CilOperand.Index(index))), Context((10, [List]), (20, [List])));

        Assert.Equal(kept ? [new LoopRoot(0, List)] : [], roots);
    }

    [Fact]
    public void AnArgumentTheLoopAssignsIsNotKept() =>
        Assert.Empty(Roots(Loop(I(21, CilOperation.StoreArgument, new CilOperand.Index(0))), Context((10, [Function]), (20, [Function]))));

    // A handler that goes on round the loop is entered from anywhere in its block.
    [Fact]
    public void ALoopWithAHandlerOnItsPassesKeepsItsWrites()
    {
        var context = Context((10, [List]), (20, [List]));
        var method = Loop(bodyExit: Test(22, 1, 4));
        var loop = (StructuredLoop)method.Body.Regions[1] with
        {
            Body = new([new StructuredIf(Occurrence(2), StructuredSequence.Empty, new([new StructuredCode(Occurrence(4))]))]),
        };
        method = method with
        {
            Blocks = method.Blocks.Add(new(4), BlockMethods.Block(4, [I(40, CilOperation.Nop)], new StructuredLeaveExit(41, new(1)))),
            Body = new([method.Body.Regions[0], loop, method.Body.Regions[2]]),
        };

        Assert.Empty(Roots(method, context));
        Assert.Single(Roots(Loop(), context));
    }

    // A block of the loop that also runs after it is entered past the writes before the loop.
    [Fact]
    public void ALoopEnteredASecondWayKeepsItsWrites() =>
        Assert.Empty(Roots(Loop(after: [new StructuredCode(Occurrence(2)), new StructuredCode(Occurrence(3))]), Context((10, [List]), (20, [List]))));

    // A pass that publishes nothing: no safepoint, or an allocation that publishes only when it calls the collector.
    [Theory]
    [InlineData("none")]
    [InlineData("deferring")]
    [InlineData("publishing")]
    public void APassThatPublishesNothingHasNothingToSave(string what)
    {
        var method = Loop(I(21, CilOperation.NewObject));
        var context = what == "none" ? Context((30, [List])) : Context((21, [List])) with { ConditionalAllocationRoots = what == "deferring" };

        Assert.Equal(what == "publishing" ? 1 : 0, Roots(method, context).Length);
    }

    // A block that throws ends the pass: that its safepoint publishes nothing decides nothing.
    [Fact]
    public void ABlockThatEndsThePassDecidesNothing()
    {
        var method = Loop();
        var throws = BlockMethods.Block(4, [I(40, CilOperation.Call), I(41, CilOperation.StoreLocal, new CilOperand.Index(2))],
            new StructuredTerminalExit(I(42, CilOperation.Throw)));
        var body = BlockMethods.Block(2, [I(20, CilOperation.Call)], Test(22, 1, 4));
        var loop = (StructuredLoop)method.Body.Regions[1] with
        {
            Body = new([new StructuredIf(Occurrence(2), StructuredSequence.Empty, new([new StructuredCode(Occurrence(4))]))]),
        };
        method = method with
        {
            Blocks = method.Blocks.SetItem(new(2), body).Add(new(4), throws),
            Body = new([method.Body.Regions[0], loop, method.Body.Regions[2]]),
        };

        Assert.Equal([new(0, List)], Roots(method, Context((10, [List]), (20, [List]), (40, []), (42, []))));
    }

    [Fact]
    public void AConstructorCallsRootsEndWhatIsKnown()
    {
        var context = Context((10, [List]));
        context = context with { RootMap = context.RootMap with { Safepoints = context.RootMap.Safepoints.Add(20, new(20, [List], [List])) } };

        Assert.Empty(Roots(Loop(), context));
    }

    // An access to an aggregate kept in locals publishes its own way.
    [Fact]
    public void AnAggregateAccessEndsWhatIsKnown()
    {
        var context = Context((10, [List]), (20, [List]));
        var access = new ManagedAggregateSsaAccess(new(1, new(0),
            new(new(ManagedAggregateStorageKind.Local, 0), 0, CliTypeIdentity.FromStackKind(CliValueKind.I4)), 4, CliValueKind.I4, false), [], []);
        MethodEmissionContext Accessing(int offset) => context with
        {
            ManagedAggregateValues = context.ManagedAggregateValues with
            {
                Plan = context.ManagedAggregateValues.Plan with { Accesses = ImmutableDictionary<int, ManagedAggregateSsaAccess>.Empty.Add(offset, access) },
            },
        };

        Assert.Empty(Roots(Loop(), Accessing(21)));
        Assert.Single(Roots(Loop(), Accessing(30)));
    }

    // An evaluation stack value is another each pass, whatever its position holds.
    [Fact]
    public void OnlyVariablesAreWritten()
    {
        var stack = new RootSource(RootSourceKind.EvaluationStack, 0);
        var context = Context((10, [stack]), (20, [stack]));
        context = context with { RootMap = context.RootMap with { Slots = context.RootMap.Slots.Add(stack, 3) } };

        Assert.Empty(Roots(Loop(), context));
    }

    // The frame is there only once a lazy frame's loop has entered it.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ALazyFrameIsWrittenOnlyOnceEntered(bool entered)
    {
        var method = Loop();
        var context = Context((10, [List]), (20, [List])) with
        {
            LazyRootFrame = new([], [])
            {
                EntryLoops = entered
                    ? ImmutableHashSet.Create<StructuredRegion>(ReferenceEqualityComparer.Instance, method.Body.Regions[1])
                    : ImmutableHashSet.Create<StructuredRegion>(ReferenceEqualityComparer.Instance),
            },
        };

        Assert.Equal(entered ? 1 : 0, Roots(method, context).Length);
    }

    // What the outer loop writes holds in the loop inside it, which writes only its own.
    [Fact]
    public void ALoopInsideAnotherWritesOnlyWhatThatOneDoesNot()
    {
        var inner = new StructuredLoop(Occurrence(2), true, new([new StructuredCode(Occurrence(3))]), StructuredSequence.Empty, StructuredSequence.Empty);
        var outer = new StructuredLoop(Occurrence(1), true, new([inner, new StructuredCode(Occurrence(4))]), StructuredSequence.Empty, StructuredSequence.Empty);
        var method = BlockMethods.Of(
            BlockMethods.Block(0, [I(0, CilOperation.Nop)], new StructuredFallthroughExit(new(1))),
            BlockMethods.Block(1, [I(10, CilOperation.Call)], Test(11, 2, 5)),
            BlockMethods.Block(2, [I(20, CilOperation.Call)], Test(21, 3, 4)),
            BlockMethods.Block(3, [I(30, CilOperation.Nop)], new StructuredBranchExit(31, new(2))),
            BlockMethods.Block(4, [I(40, CilOperation.StoreLocal, new CilOperand.Index(2))], new StructuredBranchExit(41, new(1))),
            BlockMethods.Block(5, [I(50, CilOperation.Nop)], new StructuredTerminalExit(I(51, CilOperation.Return)))) with
        {
            Body = new([new StructuredCode(Occurrence(0)), outer, new StructuredCode(Occurrence(5))]),
        };

        var planned = Planner.Plan(method, Context((10, [List]), (20, [List, Element])));

        Assert.Equal([outer, inner], planned.Select(static loop => loop.Region));
        Assert.Equal([new(0, List)], planned[0].Roots);
        Assert.Equal([new(2, Element)], planned[1].Roots);

        // The outer loop writes nothing here, so the inner one writes both.
        Assert.Equal([new(0, List), new(2, Element)], Assert.Single(Planner.Plan(method, Context((10, []), (20, [List, Element])))).Roots);
    }

    [Theory]
    [InlineData("no slots")]
    [InlineData("filter")]
    [InlineData("filter environment")]
    [InlineData("frame in an arm")]
    [InlineData("no loop")]
    public void OtherMethodsWriteNothingBeforeALoop(string why)
    {
        var context = Context((10, [List]), (20, [List]));
        if (why == "no slots") context = context with { RootMap = context.RootMap with { Slots = [], Safepoints = [] } };
        if (why == "filter") context = context with { IsFilterFunclet = true };
        if (why == "filter environment") context = context with { FilterEnvironment = new(16, 1, 0, []) };
        if (why == "frame in an arm")
        {
            context = context with
            {
                TerminalBranchValueFramePlacement = new(new TerminalBranchValueFramePlan(Occurrence(0), StructuredSequence.Empty,
                    StructuredSequence.Empty, true, [])
                { DefersRootFrame = true }, new(0, [], [], [], [])),
            };
        }
        var method = why == "no loop"
            ? BlockMethods.Of(BlockMethods.Block(0, [I(10, CilOperation.Call)], new StructuredTerminalExit(I(11, CilOperation.Return))))
            : Loop();

        Assert.Empty(Planner.Plan(method, context));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new LoopRootPublicationPlanner(null!, new FallbackPublicationClassifier()));
        Assert.Throws<ArgumentNullException>(() => new LoopRootPublicationPlanner(new StructuredBlockPredecessorReader(), null!));
        Assert.Throws<ArgumentNullException>(() => Planner.Plan(null!, Context()));
        Assert.Throws<ArgumentNullException>(() => Planner.Plan(Loop(), null!));
    }
}
