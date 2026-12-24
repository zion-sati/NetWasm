// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Origins;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.ScalarPromotion;
using static NetWasm.Compiler.Wasm.Tests.ScalarPromotion.PromotionFixture;

namespace NetWasm.Compiler.Wasm.Tests.ScalarPromotion;

public sealed class AddressTakenScalarPromotionPlannerTests
{
    private sealed class FixedFinder(params int[] locals) : IPromotableLocalFinder
    {
        public int Asked { get; private set; }

        public Dictionary<int, CliTypeIdentity> Find(StructuredMethod method)
        {
            Asked++;
            return locals.ToDictionary(static local => local, static _ => CliTypeIdentity.Primitive("i4", CliValueKind.I4));
        }
    }

    private sealed class RecordingTracker : IBlockOriginTracker
    {
        public List<int> Starts { get; } = [];

        public AddressOriginScan? Scan { get; private set; }

        public void Track(AddressOriginScan scan, AddressTakenPromotionRequest request, StructuredBlockDefinition block)
        {
            Scan = scan;
            Starts.Add(block.StartOffset);
        }
    }

    private sealed class FixedAssembler(AddressTakenScalarPromotionPlan plan) : IPromotionPlanAssembler
    {
        public AddressOriginScan? Scanned { get; private set; }

        public AddressTakenScalarPromotionPlan Assemble(AddressOriginScan scan)
        {
            Scanned = scan;
            return plan;
        }
    }

    private static readonly AddressTakenScalarPromotionPlan Planned = new(ImmutableDictionary<int, CliTypeIdentity>.Empty, ImmutableDictionary<int, AddressTakenScalarCallSynchronization>.Empty);

    private static (PromotionFixture Fixture, AddressTakenPromotionRequest Request) Request(bool enabled = true)
    {
        var fixture = new PromotionFixture();
        var target = fixture.Target(CliValueKind.Void, fixture.ByRefInt32);
        var method = fixture.Method([fixture.Int32], Step(LocalAddress(0, 0)), Step(Call(1, target), CliValueKind.ManagedAddress));
        return (fixture, fixture.Request(method, target, ManagedByRefMethodEffects.Empty, enabled));
    }

    [Fact]
    public void ADisabledPlannerPlansNothingWithoutLookingAtTheMethod()
    {
        var finder = new FixedFinder(0);
        var (_, request) = Request(enabled: false);

        Assert.Same(AddressTakenScalarPromotionPlan.Empty,
            new AddressTakenScalarPromotionPlanner(finder, new RecordingTracker(), new FixedAssembler(Planned)).Plan(request));
        Assert.Equal(0, finder.Asked);
    }

    [Fact]
    public void AMethodWithExceptionRegionsIsPlannedNothing()
    {
        var finder = new FixedFinder(0);
        var (_, request) = Request();
        var groupId = new StructuredExceptionGroupId(0);
        request = request with
        {
            Method = request.Method with
            {
                ExceptionGroups = ImmutableDictionary<StructuredExceptionGroupId, StructuredExceptionGroup>.Empty
                    .Add(groupId, new(groupId, null, 0, 2, [], [], [], null, null)),
            },
        };

        Assert.Same(AddressTakenScalarPromotionPlan.Empty,
            new AddressTakenScalarPromotionPlanner(finder, new RecordingTracker(), new FixedAssembler(Planned)).Plan(request));
        Assert.Equal(0, finder.Asked);
    }

    [Fact]
    public void AMethodWithNoPromotableLocalIsPlannedNothingWithoutTrackingItsBlocks()
    {
        var tracker = new RecordingTracker();
        var (_, request) = Request();

        Assert.Same(AddressTakenScalarPromotionPlan.Empty,
            new AddressTakenScalarPromotionPlanner(new FixedFinder(), tracker, new FixedAssembler(Planned)).Plan(request));
        Assert.Empty(tracker.Starts);
    }

    [Fact]
    public void EachBlockIsTrackedInTheOrderOfItsStartAndWhatTheScanFoundIsAssembled()
    {
        var tracker = new RecordingTracker();
        var assembler = new FixedAssembler(Planned);
        var (_, request) = Request();
        var entry = request.Method.Blocks[request.Method.EntryBlock];
        var later = new StructuredBlockId(1);
        var earlier = new StructuredBlockId(2);
        request = request with
        {
            Method = request.Method with
            {
                Blocks = request.Method.Blocks
                    .SetItem(request.Method.EntryBlock, entry with { StartOffset = 5 })
                    .Add(later, entry with { Id = later, StartOffset = 9 })
                    .Add(earlier, entry with { Id = earlier, StartOffset = 1 }),
            },
        };

        var plan = new AddressTakenScalarPromotionPlanner(new FixedFinder(0, 1), tracker, assembler).Plan(request);

        Assert.Same(Planned, plan);
        Assert.Equal([1, 5, 9], tracker.Starts);
        Assert.Same(tracker.Scan, assembler.Scanned);
        Assert.Equal([0, 1], assembler.Scanned!.Promoted.Keys.Order());
    }

    [Fact]
    public void ARequestAndItsPartsAreRequired()
    {
        var planner = new AddressTakenScalarPromotionPlanner(new FixedFinder(), new RecordingTracker(), new FixedAssembler(Planned));
        var (_, valid) = Request();

        Assert.Throws<ArgumentNullException>(() => planner.Plan(null!));
        Assert.Throws<ArgumentNullException>(() => planner.Plan(valid with { Method = null! }));
        Assert.Throws<ArgumentNullException>(() => planner.Plan(valid with { CallSites = null! }));
        Assert.Throws<ArgumentNullException>(() => planner.Plan(valid with { ByRefEffects = null! }));
    }

    [Fact]
    public void RejectsMissingCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new AddressTakenScalarPromotionPlanner(null!, new RecordingTracker(), new FixedAssembler(Planned)));
        Assert.Throws<ArgumentNullException>(() => new AddressTakenScalarPromotionPlanner(new FixedFinder(), null!, new FixedAssembler(Planned)));
        Assert.Throws<ArgumentNullException>(() => new AddressTakenScalarPromotionPlanner(new FixedFinder(), new RecordingTracker(), null!));
    }

    [Fact]
    public void TheFactoryComposesAPlannerThatPromotesALocalWhoseAddressOnlyACallTakes()
    {
        var fixture = new PromotionFixture();
        var target = fixture.Target(CliValueKind.Void, fixture.ByRefInt32);
        var method = fixture.Method([fixture.Int32], Step(LocalAddress(0, 0)), Step(Call(1, target), CliValueKind.ManagedAddress));

        var plan = AddressTakenScalarPromotionPlannerFactory.Create()
            .Plan(fixture.Request(method, target, ManagedByRefMethodEffects.Empty));

        Assert.Equal([0], plan.PromotedLocals.Keys);
        Assert.Equal([0], plan.CallSynchronizations[1].LocalIndices);
    }
}
