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

public sealed class AggregatePromotionAssemblerTests
{
    private static readonly StructuredMethod Body = Method([Aggregate, Aggregate],
        [[(I(0, CilOperation.LoadField), 0), (I(1, CilOperation.StoreField), 0), (I(2, CilOperation.LoadField), 0)]]);

    private static Dictionary<int, AddressTakenAggregateLocalPlan> Candidates() => new()
    {
        [0] = AddressTakenAggregateLocalPlan.CreateI4Storage(Aggregate, 8),
        [1] = AddressTakenAggregateLocalPlan.CreateI4Storage(Aggregate, 8),
    };

    private static AddressOriginScan Scan(params int[] rejected)
    {
        var scan = new AddressOriginScan(new Dictionary<int, CliTypeIdentity> { [0] = Aggregate, [1] = Aggregate });
        scan.Rejected.UnionWith(rejected);
        scan.Projections[0] = new(0, 0, 4, CliValueKind.I4);
        scan.Projections[1] = new(0, 4, 4, CliValueKind.I4);
        scan.Projections[2] = new(1, 0, 4, CliValueKind.I4);
        var call = new PendingCallSynchronization();
        call.Locals.Add(0);
        call.Reloads.Add(0);
        scan.Synchronizations[5] = call;
        return scan;
    }

    [Fact]
    public void KeepsTheLocalsThatDidNotEscapeAndWhoseLanesPay()
    {
        var steps = new Steps(lanes: 1);

        var plan = new AggregatePromotionAssembler(steps, steps, steps).Assemble(Body, Candidates(), Scan());

        // Local 1 has one projection for its lane, local 0 two.
        Assert.Equal([0], plan.PromotedLocals.Keys);
        Assert.Equal([0, 1], plan.Projections.Keys.Order());
        Assert.Equal([2, 0], steps.Touches);
        Assert.Equal([0], steps.Promoted);
        Assert.Same(steps.Synchronizations, plan.CallSynchronizations);
    }

    [Fact]
    public void PlansNothingWhenNoCandidateIsLeft()
    {
        var steps = new Steps(lanes: 1);
        var assembler = new AggregatePromotionAssembler(steps, steps, steps);

        Assert.Same(AddressTakenAggregatePromotionPlan.Empty, assembler.Assemble(Body, Candidates(), Scan(0, 1)));
        Assert.Same(AddressTakenAggregatePromotionPlan.Empty, assembler.Assemble(Body, Candidates(), Scan(0)));
    }

    [Fact]
    public void RejectsMissingCollaborators()
    {
        var s = new Steps(1);
        Assert.Throws<ArgumentNullException>(() => new AggregatePromotionAssembler(null!, s, s));
        Assert.Throws<ArgumentNullException>(() => new AggregatePromotionAssembler(s, null!, s));
        Assert.Throws<ArgumentNullException>(() => new AggregatePromotionAssembler(s, s, null!));
    }

    private sealed class Steps(int lanes) : IAggregateStorageSlotSelector, IProjectionTrafficDecider, IAggregateSynchronizationPlanner
    {
        public List<int> Touches { get; } = [];
        public int[] Promoted { get; private set; } = [];
        public ImmutableDictionary<int, AddressTakenAggregateCallSynchronization> Synchronizations { get; } =
            ImmutableDictionary<int, AddressTakenAggregateCallSynchronization>.Empty.Add(5, new([0], [0]));

        public ImmutableArray<AddressTakenAggregateStorageSlot> Select(int size,
            IEnumerable<KeyValuePair<int, AddressTakenAggregateProjection>> projections,
            Dictionary<int, CilOperation> operations, int synchronizationTouches)
        {
            Touches.Add(synchronizationTouches);
            Assert.All(projections, projection => Assert.True(operations.ContainsKey(projection.Key)));
            return [.. Enumerable.Range(0, lanes).Select(lane => new AddressTakenAggregateStorageSlot(lane * 8, 8, CliValueKind.I8))];
        }

        public bool Decide(int projections, int laneCount) => projections >= laneCount * 2;

        public ImmutableDictionary<int, AddressTakenAggregateCallSynchronization> Plan(StructuredMethod method,
            ImmutableHashSet<int> promotedLocals, ImmutableDictionary<int, AddressTakenAggregateProjection> projections,
            IReadOnlyDictionary<int, PendingCallSynchronization> callEffects)
        {
            Promoted = [.. promotedLocals];
            return Synchronizations;
        }
    }
}
