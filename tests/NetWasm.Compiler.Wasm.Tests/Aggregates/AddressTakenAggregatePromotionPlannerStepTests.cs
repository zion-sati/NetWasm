// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Core.IntermediateRepresentation.Identity;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Aggregates;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.ByRefAggregates;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Origins;
using static NetWasm.Compiler.Wasm.Tests.Aggregates.AggregateFixture;

namespace NetWasm.Compiler.Wasm.Tests.Aggregates;

public sealed class AddressTakenAggregatePromotionPlannerStepTests
{
    private static AddressTakenPromotionRequest Request(StructuredMethod method, bool enabled = true) => new(
        method, Caller,
        Lookups.Of(ImmutableDictionary<ManagedCallSiteKey, ManagedCallSite>.Empty),
        Lookups.Of(ImmutableDictionary<string, ManagedByRefMethodEffects>.Empty), enabled);

    private static readonly StructuredMethod Body = Method([Aggregate], [[(I(4, CilOperation.Nop), 0)], [(I(9, CilOperation.Nop), 0)]]);

    [Fact]
    public void TracksEveryBlockInOrderForTheCandidatesFoundAndAssembles()
    {
        var steps = new Steps(candidates: true);

        var plan = new AddressTakenAggregatePromotionPlanner(steps, steps, steps).Plan(Request(Body));

        Assert.Same(steps.Result, plan);
        Assert.Equal([4, 9], steps.Tracked);
        Assert.Equal(Aggregate, steps.Scan!.Promoted[0]);
    }

    [Fact]
    public void PlansNothingWhenDisabledOrWithoutCandidates()
    {
        var steps = new Steps(candidates: false);
        var planner = new AddressTakenAggregatePromotionPlanner(steps, steps, steps);

        Assert.Same(AddressTakenAggregatePromotionPlan.Empty, planner.Plan(Request(Body, enabled: false)));
        Assert.Same(AddressTakenAggregatePromotionPlan.Empty, planner.Plan(Request(Body with
        {
            ExceptionGroups = ImmutableDictionary<StructuredExceptionGroupId, StructuredExceptionGroup>.Empty
                .Add(new(0), null!),
        })));
        Assert.Same(AddressTakenAggregatePromotionPlan.Empty, planner.Plan(Request(Body)));
        Assert.Empty(steps.Tracked);
    }

    [Fact]
    public void RejectsMissingCollaboratorsAndRequests()
    {
        var s = new Steps(true);
        Assert.Throws<ArgumentNullException>(() => new AddressTakenAggregatePromotionPlanner(null!, s, s));
        Assert.Throws<ArgumentNullException>(() => new AddressTakenAggregatePromotionPlanner(s, null!, s));
        Assert.Throws<ArgumentNullException>(() => new AddressTakenAggregatePromotionPlanner(s, s, null!));
        var planner = new AddressTakenAggregatePromotionPlanner(s, s, s);
        Assert.Throws<ArgumentNullException>(() => planner.Plan(null!));
        Assert.Throws<ArgumentNullException>(() => planner.Plan(Request(Body) with { Method = null! }));
        Assert.Throws<ArgumentNullException>(() => planner.Plan(Request(Body) with { CallSites = null! }));
        Assert.Throws<ArgumentNullException>(() => planner.Plan(Request(Body) with { ByRefEffects = null! }));
    }

    [Fact]
    public void TheFactoryComposesAPlanner()
    {
        var fixture = new AggregateFixture();

        var planner = AddressTakenAggregatePromotionPlannerFactory.Create(fixture, fixture, fixture, fixture);

        Assert.Same(AddressTakenAggregatePromotionPlan.Empty, planner.Plan(Request(Body)));
    }

    private sealed class Steps(bool candidates) : IAggregateLocalFinder, IBlockOriginTracker, IAggregatePromotionAssembler
    {
        public AddressTakenAggregatePromotionPlan Result { get; } = new([], [], []);
        public List<int> Tracked { get; } = [];
        public AddressOriginScan? Scan { get; private set; }

        public Dictionary<int, AddressTakenAggregateLocalPlan> Find(StructuredMethod method) => candidates
            ? new() { [0] = AddressTakenAggregateLocalPlan.CreateI4Storage(Aggregate, 8) }
            : [];

        public void Track(AddressOriginScan scan, AddressTakenPromotionRequest request, StructuredBlockDefinition block) =>
            Tracked.Add(block.StartOffset);

        public AddressTakenAggregatePromotionPlan Assemble(StructuredMethod method,
            IReadOnlyDictionary<int, AddressTakenAggregateLocalPlan> found, AddressOriginScan scan)
        {
            Scan = scan;
            return Result;
        }
    }
}
