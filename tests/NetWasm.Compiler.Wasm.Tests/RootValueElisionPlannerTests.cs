// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Values;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;

public sealed class RootValueElisionPlannerTests
{
    private readonly IRootValueElisionPlanner _planner =
        Assert.IsAssignableFrom<IRootValueElisionPlanner>(new RootValueElisionPlanner(new StructuredBlockPredecessorReader(), new DeferredRootSelector()));
    private static readonly RootSource Source = new(RootSourceKind.Argument, 0);

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(3, false)]
    public void ExitsHoldTheSameValuesOnlyWhenEverySlotMatches(int change, bool same)
    {
        var other = new RootSource(RootSourceKind.Local, 1);
        var left = ImmutableDictionary<int, RootSource>.Empty.Add(0, Source).Add(1, other);
        var right = change switch
        {
            0 => left,
            1 => left.Remove(1),
            2 => left.Remove(1).Add(2, other),
            _ => left.SetItem(1, Source),
        };

        Assert.Equal(same, RootValueElisionPlanner.HoldTheSameValues(left, right));
    }

    [Fact]
    public void RejectsAMissingCollaborator()
    {
        Assert.Throws<ArgumentNullException>(() => new RootValueElisionPlanner(null!, new DeferredRootSelector()));
        Assert.Throws<ArgumentNullException>(() => new RootValueElisionPlanner(new StructuredBlockPredecessorReader(), null!));
    }

    // A loop's block meets its back edge: a value published before the loop and in it, never
    // assigned, still holds its slot when the block repeats.
    [Fact]
    public void ALoopKeepsAValuePublishedOnEveryPathIntoIt()
    {
        var context = Context([new(0, [Source], []), new(1, [Source], []), new(3, [Source], [])]);
        var method = BlockMethods.Of(
            BlockMethods.Block(0, [I(0, CilOperation.Call)], new StructuredFallthroughExit(new(1))),
            BlockMethods.Block(1, [I(1, CilOperation.Call)], new StructuredConditionalExit(
                new(2, CilOperation.BranchIfTrue, 0, CliValueKind.I4, null), new(1), new(2))),
            BlockMethods.Block(2, [I(3, CilOperation.Call)], new StructuredTerminalExit(I(4, CilOperation.Return))));

        var plan = _planner.Plan(method, context);

        Assert.Equal([0], plan[1]);
        Assert.Equal([0], plan[3]);
    }

    [Fact]
    public void RepeatedLiveValuesAreSkippedButDeadSlotsMustStillBeCleared()
    {
        var context = Context([new(0, [Source], []), new(1, [Source], []),
            new(2, [], []), new(3, [Source], [])]);
        var plan = _planner.Plan(Method(Enumerable.Range(0, 4).Select(i => I(i, CilOperation.Call)).ToImmutableArray()), context);
        Assert.Empty(plan[0]);
        Assert.Contains(0, plan[1]);
        Assert.Empty(plan[2]);
        Assert.Empty(plan[3]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AssignmentsInvalidatePublishedValues(bool argument)
    {
        var source = new RootSource(argument ? RootSourceKind.Argument : RootSourceKind.Local, 0);
        var context = Context([new(0, [source], []), new(2, [source], [])], source);
        var plan = _planner.Plan(Method([I(0, CilOperation.Call),
            I(1, argument ? CilOperation.StoreArgument : CilOperation.StoreLocal, new CilOperand.Index(0)),
            I(2, CilOperation.Call)]), context);
        Assert.Empty(plan[2]);
    }

    [Fact]
    public void ConstructorPhasesResetPublicationFacts()
    {
        var context = Context([new(0, [Source], []), new(1, [Source], [Source]), new(2, [Source], [])]);
        var plan = _planner.Plan(Method([I(0, CilOperation.Call), I(1, CilOperation.NewObject), I(2, CilOperation.Call)]), context);
        Assert.Empty(plan[1]);
        Assert.Empty(plan[2]);
    }

    // A static field access and an inline string allocation publish on a rare branch, after which a slot keeps only a value
    // it already held.
    [Theory]
    [InlineData(CilOperation.StoreStaticField, false)]
    [InlineData(CilOperation.Call, true)]
    public void EveryRarePublicationKeepsOnlyValuesPublishedBeforeIt(CilOperation operation, bool stringAllocation)
    {
        var context = Context([new(0, [Source], []), new(1, [Source], [])]) with { StringAllocations = stringAllocation ? [0] : [] };
        Assert.Empty(_planner.Plan(Method([I(0, operation), I(1, CilOperation.Call)]), context)[1]);
    }

    // An allocation that bumps its run inline publishes only when it calls the
    // collector, so afterwards a slot keeps only a value it already held.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ConditionalAllocationsKeepOnlyValuesPublishedBeforeThem(bool conditional)
    {
        var other = new RootSource(RootSourceKind.Argument, 1);
        var context = Context([new(0, [Source], []), new(1, [Source, other], []), new(2, [Source, other], [])]);
        context = context with
        {
            RootMap = context.RootMap with { Slots = context.RootMap.Slots.Add(other, 1) },
            ConditionalAllocationRoots = conditional,
        };
        var plan = _planner.Plan(Method([I(0, CilOperation.Call), I(1, CilOperation.NewObject), I(2, CilOperation.Call)]), context);
        Assert.Equal([0], plan[1]);
        Assert.Contains(0, plan[2]);
        Assert.Equal(!conditional, plan[2].Contains(1));
    }

    // So does a call that publishes only for one of its targets.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ACallWithAnIdleTargetKeepsOnlyValuesPublishedBeforeIt(bool idle)
    {
        var other = new RootSource(RootSourceKind.Argument, 1);
        var context = Context([new(0, [Source], []), new(1, [Source, other], []) { IdleTargets = idle ? ["idle"] : [] }, new(2, [Source, other], [])]);
        context = context with { RootMap = context.RootMap with { Slots = context.RootMap.Slots.Add(other, 1) } };
        var plan = _planner.Plan(Method([I(0, CilOperation.Call), I(1, CilOperation.CallVirtual), I(2, CilOperation.Call)]), context);
        Assert.Equal([0], plan[1]);
        Assert.Contains(0, plan[2]);
        Assert.Equal(!idle, plan[2].Contains(1));
    }

    // A stable variable published on every ordinary path into a block, and not assigned since,
    // still holds its slot there; an assignment on one path means it is published again.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PublishedValuesFollowOrdinaryEdgesAndMeetAtJoins(bool oneArmAssigns)
    {
        var context = Context([new(0, [Source], []), new(2, [Source], []), new(6, [Source], [])]);
        var method = BlockMethods.Of(
            BlockMethods.Block(0, [I(0, CilOperation.Call)], new StructuredConditionalExit(
                new(1, CilOperation.BranchIfTrue, 0, CliValueKind.I4, null), new(1), new(2))),
            BlockMethods.Block(1, [I(2, CilOperation.Call)], new StructuredBranchExit(3, new(3))),
            BlockMethods.Block(2, oneArmAssigns ? [I(4, CilOperation.StoreArgument, new CilOperand.Index(0))] : [I(4, CilOperation.Nop)],
                new StructuredFallthroughExit(new(3))),
            BlockMethods.Block(3, [I(6, CilOperation.Call)], new StructuredTerminalExit(I(7, CilOperation.Return))));

        var plan = _planner.Plan(method, context);

        Assert.Empty(plan[0]);
        Assert.Equal([0], plan[2]);
        Assert.Equal(!oneArmAssigns, plan[6].Contains(0));
    }

    [Fact]
    public void ADeferredRootFrameKeepsPublishedValuesWithinBlocks()
    {
        var context = Context([new(0, [Source], []), new(2, [Source], [])]) with
        {
            TerminalBranchValueFramePlacement = new(new TerminalBranchValueFramePlan(
                new(new(0), StructuredBlockRole.Owner), StructuredSequence.Empty, StructuredSequence.Empty, true, [])
            {
                DefersRootFrame = true,
            }, new(0, [], [], [], [])),
        };
        var method = BlockMethods.Of(
            BlockMethods.Block(0, [I(0, CilOperation.Call)], new StructuredFallthroughExit(new(1))),
            BlockMethods.Block(1, [I(2, CilOperation.Call)], new StructuredTerminalExit(I(3, CilOperation.Return))));

        Assert.Empty(_planner.Plan(method, context)[2]);
    }

    [Fact]
    public void FactsDoNotCrossBlockEntries()
    {
        var context = Context([new(0, [Source], []), new(1, [Source], [])]);
        var method = Method([I(0, CilOperation.Call)]);
        var second = new StructuredBlockDefinition(new(1), 1, [I(1, CilOperation.Call)], [],
            new StructuredFallthroughExit(null))
        { EndOffset = 2 };
        var plan = _planner.Plan(method with { Blocks = method.Blocks.Add(second.Id, second) }, context);
        Assert.Empty(plan[1]);
    }

    [Theory]
    [InlineData(RootSourceKind.EvaluationStack, -1)]
    [InlineData(RootSourceKind.ManagedAddressLocal, -1)]
    [InlineData(RootSourceKind.Argument, 0)]
    public void UnstableSourcesAreNeverSkipped(RootSourceKind kind, int byteOffset)
    {
        var source = new RootSource(kind, 0, byteOffset);
        var context = Context([new(0, [source], []), new(1, [source], [])], source);
        var plan = _planner.Plan(Method([I(0, CilOperation.Call), I(1, CilOperation.Call)]), context);
        Assert.Empty(plan[1]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AddressableVariablesMustBeRepublishedAfterCalls(bool argument)
    {
        var source = new RootSource(argument ? RootSourceKind.Argument : RootSourceKind.Local, 0);
        var context = Context([new(0, [source], []), new(1, [source], [])], source);
        context = context with
        {
            ValueLayout = argument
            ? context.ValueLayout with { ArgumentOffsets = ImmutableDictionary<int, int>.Empty.Add(0, 0) }
            : context.ValueLayout with { SpilledScalarLocals = [0] }
        };
        var plan = _planner.Plan(Method([I(0, CilOperation.Call), I(1, CilOperation.Call)]), context);
        Assert.Empty(plan[1]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CapturedVariablesMustBeRepublishedAfterCalls(bool argument)
    {
        var source = new RootSource(argument ? RootSourceKind.Argument : RootSourceKind.Local, 0);
        var context = Context([new(0, [source], []), new(1, [source], [])], source);
        var slot = new CapturedSlot(argument, 0);
        context = context with
        {
            FilterEnvironment = context.FilterEnvironment with
            {
                Captures = ImmutableDictionary<CapturedSlot, FilterCapture>.Empty.Add(slot,
                new(slot, CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference), 0, [])),
            }
        };
        var plan = _planner.Plan(Method([I(0, CilOperation.Call), I(1, CilOperation.Call)]), context);
        Assert.Empty(plan[1]);
    }

    [Fact]
    public void ReusingPhysicalSlotsInvalidatesPreviousValues()
    {
        var other = new RootSource(RootSourceKind.Local, 0);
        var context = Context([new(0, [Source], []), new(1, [other], []), new(2, [Source], [])]);
        context = context with { RootMap = context.RootMap with { Slots = context.RootMap.Slots.Add(other, 0) } };
        var plan = _planner.Plan(Method([I(0, CilOperation.Call), I(1, CilOperation.Call), I(2, CilOperation.Call)]), context);
        Assert.Empty(plan[1]);
        Assert.Empty(plan[2]);
    }

    [Fact]
    public void ClonedOffsetsIntersectProofsAcrossOccurrences()
    {
        var context = Context([new(0, [Source], []), new(1, [Source], [])]);
        var method = Method([I(0, CilOperation.Call), I(1, CilOperation.Call)]);
        var second = new StructuredBlockDefinition(new(1), 1, [I(1, CilOperation.Call)], [],
            new StructuredFallthroughExit(null))
        { EndOffset = 2 };
        var plan = _planner.Plan(method with { Blocks = method.Blocks.Add(second.Id, second) }, context);
        Assert.Empty(plan[1]);
    }

    [Fact]
    public void TerminalSafepointsUseTheSamePublicationProof()
    {
        var context = Context([new(0, [Source], []), new(2, [Source], [])]);
        var method = Method([I(0, CilOperation.Call), I(1, CilOperation.LoadArgument, new CilOperand.Index(0))]);
        var block = method.Blocks[new(0)] with { Exit = new StructuredTerminalExit(I(2, CilOperation.Throw)) };
        var plan = _planner.Plan(method with { Blocks = method.Blocks.SetItem(block.Id, block) }, context);
        Assert.Contains(0, plan[2]);
    }

    [Fact]
    public void BypassedAggregateInstructionsDiscardPublicationKnowledge()
    {
        var context = Context([new(0, [Source], []), new(1, [Source], []), new(2, [Source], [])]);
        var access = new ManagedAggregateSsaAccess(new(1, new(0),
            new(new(ManagedAggregateStorageKind.Local, 0), 0, CliTypeIdentity.FromStackKind(CliValueKind.I4)),
            4, CliValueKind.I4, false), [], []);
        context = context with
        {
            ManagedAggregateValues = context.ManagedAggregateValues with
            {
                Plan = context.ManagedAggregateValues.Plan with
                { Accesses = ImmutableDictionary<int, ManagedAggregateSsaAccess>.Empty.Add(1, access) },
            }
        };
        var plan = _planner.Plan(Method([I(0, CilOperation.Call), I(1, CilOperation.LoadObject), I(2, CilOperation.Call)]), context);
        Assert.False(plan.ContainsKey(1));
        Assert.Empty(plan[2]);
    }

    // An evaluation-stack value stays published until the stack drops to its position. Here a value sits at position
    // 0 under two calls; between them a push and a store leave it (published at the first call, skipped at the
    // second), a pop takes it (published again), and a call with a result, its height unchanged, may have replaced it.
    [Theory]
    [InlineData(CilOperation.LoadNull, new[] { 1, 1, 2, 1 }, true)]
    [InlineData(CilOperation.Pop, new[] { 1, 1, 0, 1 }, false)]
    [InlineData(CilOperation.Add, new[] { 1, 1, 1, 1 }, false)]
    public void AnEvaluationStackValueIsPublishedUntilTheStackDropsToIt(CilOperation between, int[] heights, bool skipped)
    {
        var source = new RootSource(RootSourceKind.EvaluationStack, 0);
        var context = Context([new(0, [source], []), new(3, [source], [])], source);
        var second = between == CilOperation.LoadNull ? I(2, CilOperation.StoreLocal, new CilOperand.Index(0)) : I(2, CilOperation.Nop);
        var plan = _planner.Plan(Method([I(0, CilOperation.Nop), I(1, between), second, I(3, CilOperation.Call)], heights), context);
        Assert.Empty(plan[0]);
        Assert.Equal(skipped, plan[3].Contains(0));
    }

    // A taller stack after an instruction keeps every position, a dup's included; a store keeps every position below
    // its height after; anything else of unknown pushes loses the top one; a block's last instruction is taken to pop
    // two; without heights nothing is kept.
    [Fact]
    public void KeptPositionsFollowTheHeightsAroundAnInstruction()
    {
        var instructions = ImmutableArray.Create(I(0, CilOperation.Duplicate), I(1, CilOperation.StoreLocal, new CilOperand.Index(0)),
            I(2, CilOperation.Add), I(3, CilOperation.Nop), I(4, CilOperation.Pop));
        var method = Method(instructions, [3, 4, 3, 2, 3]);
        Assert.Equal(3, RootValueElisionPlanner.KeptStackPositions(method, instructions, 0));
        Assert.Equal(3, RootValueElisionPlanner.KeptStackPositions(method, instructions, 1));
        Assert.Equal(1, RootValueElisionPlanner.KeptStackPositions(method, instructions, 2));
        Assert.Equal(2, RootValueElisionPlanner.KeptStackPositions(method, instructions, 3));
        Assert.Equal(1, RootValueElisionPlanner.KeptStackPositions(method, instructions, 4));
        Assert.Equal(0, RootValueElisionPlanner.KeptStackPositions(Method(instructions), instructions, 0));
    }

    // A call keeps every position below its height after it when it returns nothing, and loses the top one when it
    // returns a value, as does a call whose target is not a method instance; a store keeps every position below its
    // height after it, an element's, an object's and initobj's as well as a local's, argument's or field's.
    [Fact]
    public void ACallOrStoreKeepsThePositionItPushesIntoOnlyWhenItPushesNothing()
    {
        var instructions = ImmutableArray.Create(Call(0, CliValueKind.Void), Call(1, CliValueKind.I4),
            I(2, CilOperation.CallVirtual), I(3, CilOperation.Nop));
        var method = Method(instructions, [3, 2, 3, 3]);
        Assert.Equal(2, RootValueElisionPlanner.KeptStackPositions(method, instructions, 0));
        Assert.Equal(2, RootValueElisionPlanner.KeptStackPositions(method, instructions, 1));
        Assert.Equal(2, RootValueElisionPlanner.KeptStackPositions(method, instructions, 2));
        var stores = ImmutableArray.Create(I(0, CilOperation.StoreArgument, new CilOperand.Index(0)),
            I(1, CilOperation.StoreField), I(2, CilOperation.StoreStaticField), I(3, CilOperation.Nop));
        var storing = Method(stores, [4, 3, 1, 0]);
        Assert.Equal(3, RootValueElisionPlanner.KeptStackPositions(storing, stores, 0));
        Assert.Equal(1, RootValueElisionPlanner.KeptStackPositions(storing, stores, 1));
        Assert.Equal(0, RootValueElisionPlanner.KeptStackPositions(storing, stores, 2));
        var elements = ImmutableArray.Create(I(0, CilOperation.StoreArrayElementReference), I(1, CilOperation.StoreObject),
            I(2, CilOperation.InitializeObject), I(3, CilOperation.Nop));
        var initializing = Method(elements, [7, 4, 2, 1]);
        Assert.Equal(4, RootValueElisionPlanner.KeptStackPositions(initializing, elements, 0));
        Assert.Equal(2, RootValueElisionPlanner.KeptStackPositions(initializing, elements, 1));
        Assert.Equal(1, RootValueElisionPlanner.KeptStackPositions(initializing, elements, 2));

        static CilInstruction Call(int offset, CliValueKind result)
        {
            var target = new FakeProgram().GetMethod(EntryKey);
            var signature = new MethodSignatureModel(result, []);
            return I(offset, CilOperation.Call, new CilOperand.MethodInstance(new(
                target with { Signature = signature }, CliTypeIdentity.Named(Assembly, "Test", "Type", false), [], signature)));
        }
    }

    // A root a throw-only point left unpublished (its slot known null there) is not in its slot afterwards, so the next
    // point that collects stores it; one that point published is skipped at the next as usual.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ARootLeftUnpublishedIsStoredAtTheNextPointThatCollects(bool deferred)
    {
        var context = Context([new(0, [Source], []) { Deferrable = [Source] }, new(1, [Source], [])]) with
        {
            RootClearElisions = ImmutableDictionary<(int Offset, bool ConstructorCall), RootSlotSet>.Empty
                .Add((0, false), RootSlotSet.Of(1, deferred ? [0] : [])),
        };

        var plan = _planner.Plan(Method([I(0, CilOperation.Call), I(1, CilOperation.Call)]), context);

        Assert.Equal(!deferred, plan[1].Contains(0));
    }

    private static MethodEmissionContext Context(IEnumerable<SafepointRootMap> points, RootSource? source = null) =>
        CreateMethodEmissionContext() with
        {
            RootMap = new(EntryKey, ImmutableDictionary<RootSource, int>.Empty.Add(source ?? Source, 0),
                points.ToImmutableDictionary(point => point.IlOffset)),
        };

    private static StructuredMethod Method(ImmutableArray<CilInstruction> instructions, int[] heights) =>
        Method(instructions) with
        {
            InstructionEntryStacks = instructions.Select((instruction, index) => (instruction.Offset, heights[index]))
                .ToImmutableDictionary(pair => pair.Offset,
                    pair => Enumerable.Repeat(CliValueKind.ManagedReference, pair.Item2).ToImmutableArray()),
        };

    private static StructuredMethod Method(ImmutableArray<CilInstruction> instructions)
    {
        var definition = new MethodDefinitionModel(EntryKey, TypeKey, "Run", true,
            MethodSignatureModel.Create(CliValueKind.Void), 1);
        var block = new StructuredBlockDefinition(new(0), 0, instructions, [],
            new StructuredFallthroughExit(null))
        { EndOffset = instructions.Length };
        return new(new(definition, null, 1, [], [], instructions), new(0),
            ImmutableDictionary<StructuredBlockId, StructuredBlockDefinition>.Empty.Add(block.Id, block),
            StructuredSequence.Empty, [], [], []);
    }
}
