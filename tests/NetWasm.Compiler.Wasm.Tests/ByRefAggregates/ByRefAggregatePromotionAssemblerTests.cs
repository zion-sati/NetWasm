// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Core.IntermediateRepresentation.Identity;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Tests.Aggregates;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Aggregates;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.ByRefAggregates;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Origins;
using static NetWasm.Compiler.Wasm.Tests.Aggregates.AggregateFixture;

namespace NetWasm.Compiler.Wasm.Tests.ByRefAggregates;

using static ByRefFixture;

public sealed class ByRefAggregatePromotionAssemblerTests
{
    private static readonly StructuredMethod Body = AggregateFixture.Method([AggregateFixture.Aggregate],
        [[(AggregateFixture.I(0, CilOperation.LoadField), 0), (AggregateFixture.I(1, CilOperation.StoreField), 0)]]);

    private static ByRefOriginScan Scan(int projections, params int[] rejected)
    {
        var scan = ByRefFixture.Scan();
        scan.Rejected.UnionWith(rejected);
        for (var offset = 0; offset < projections; offset++)
        {
            scan.Projections[offset] = new(0, offset * 4, 4, CliValueKind.I4, false);
        }
        return scan;
    }

    [Fact]
    public void KeepsTheParameterWhoseLanesPay()
    {
        var steps = new Steps();

        var plan = new ByRefAggregatePromotionAssembler(steps, steps).Assemble(Body, Scan(2));

        Assert.Equal([0], plan.PromotedParameters.Keys);
        Assert.Equal([0, 1], plan.Projections.Keys.Order());
        Assert.Equal(0, steps.Touches);
        Assert.Equal(2, steps.Projections);
    }

    [Fact]
    public void PlansNothingForAParameterThatEscapedOrDoesNotPay()
    {
        var steps = new Steps();
        var assembler = new ByRefAggregatePromotionAssembler(steps, steps);

        Assert.Same(ManagedByRefAggregatePromotionPlan.Empty, assembler.Assemble(Body, Scan(2, 0)));
        Assert.Same(ManagedByRefAggregatePromotionPlan.Empty, assembler.Assemble(Body, Scan(1)));
    }

    [Fact]
    public void RejectsMissingCollaborators()
    {
        var s = new Steps();
        Assert.Throws<ArgumentNullException>(() => new ByRefAggregatePromotionAssembler(null!, s));
        Assert.Throws<ArgumentNullException>(() => new ByRefAggregatePromotionAssembler(s, null!));
    }

    private sealed class Steps : IAggregateStorageSlotSelector, IProjectionTrafficDecider
    {
        public int Touches { get; private set; } = -1;
        public int Projections { get; private set; }

        public ImmutableArray<AddressTakenAggregateStorageSlot> Select(int size,
            IEnumerable<KeyValuePair<int, AddressTakenAggregateProjection>> projections,
            Dictionary<int, CilOperation> operations, int synchronizationTouches)
        {
            Touches = synchronizationTouches;
            Projections = projections.Count();
            return [new(0, 8, CliValueKind.I8)];
        }

        public bool Decide(int projections, int lanes) => projections >= lanes * 2;
    }
}
