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

public sealed class ManagedByRefAggregatePromotionPlannerStepTests
{
    private static readonly StructuredMethod Body = AggregateFixture.Method([AggregateFixture.Aggregate],
        [[(AggregateFixture.I(4, CilOperation.Nop), 0)], [(AggregateFixture.I(9, CilOperation.Nop), 0)]]);

    private static ManagedByRefAggregatePromotionRequest Request(StructuredMethod method, bool enabled = true) => new(
        method, AggregateFixture.Caller,
        Lookups.Of(ImmutableDictionary<ManagedCallSiteKey, ManagedCallSite>.Empty), enabled);

    [Fact]
    public void TracksEveryBlockInOrderForTheOneCandidateAndAssembles()
    {
        var steps = new Steps(candidates: 1);

        var plan = new ManagedByRefAggregatePromotionPlanner(steps, steps, steps).Plan(Request(Body));

        Assert.Same(steps.Result, plan);
        Assert.Equal([4, 9], steps.Tracked);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void PlansNothingWithoutExactlyOneCandidate(int candidates)
    {
        var steps = new Steps(candidates);
        var planner = new ManagedByRefAggregatePromotionPlanner(steps, steps, steps);

        Assert.Same(ManagedByRefAggregatePromotionPlan.Empty, planner.Plan(Request(Body)));
        Assert.Empty(steps.Tracked);
    }

    [Fact]
    public void PlansNothingWhenDisabledOrWithExceptionRegions()
    {
        var steps = new Steps(candidates: 1);
        var planner = new ManagedByRefAggregatePromotionPlanner(steps, steps, steps);

        Assert.Same(ManagedByRefAggregatePromotionPlan.Empty, planner.Plan(Request(Body, enabled: false)));
        Assert.Same(ManagedByRefAggregatePromotionPlan.Empty, planner.Plan(Request(Body with
        {
            ExceptionGroups = ImmutableDictionary<StructuredExceptionGroupId, StructuredExceptionGroup>.Empty
                .Add(new(0), null!),
        })));
        Assert.Empty(steps.Tracked);
    }

    [Fact]
    public void RejectsMissingCollaboratorsAndRequests()
    {
        var s = new Steps(1);
        Assert.Throws<ArgumentNullException>(() => new ManagedByRefAggregatePromotionPlanner(null!, s, s));
        Assert.Throws<ArgumentNullException>(() => new ManagedByRefAggregatePromotionPlanner(s, null!, s));
        Assert.Throws<ArgumentNullException>(() => new ManagedByRefAggregatePromotionPlanner(s, s, null!));
        var planner = new ManagedByRefAggregatePromotionPlanner(s, s, s);
        Assert.Throws<ArgumentNullException>(() => planner.Plan(null!));
        Assert.Throws<ArgumentNullException>(() => planner.Plan(Request(Body) with { Method = null! }));
        Assert.Throws<ArgumentNullException>(() => planner.Plan(Request(Body) with { CallSites = null! }));
    }

    [Fact]
    public void TheFactoryComposesAPlanner()
    {
        var fixture = new AggregateFixture();
        var planner = ManagedByRefAggregatePromotionPlannerFactory.Create(
            fixture, fixture, fixture, fixture, new Unused(), new Unused(), new Unused(), new Unused(), new Unused());

        Assert.Same(ManagedByRefAggregatePromotionPlan.Empty, planner.Plan(Request(Body)));
    }

    private sealed class Unused : IArgumentSignatureTypeResolver, ICilTypeOperandResolver, IRuntimeIntrinsicRegistry, ITypeRepository, IMethodRepository
    {
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => throw new InvalidOperationException();
        public MethodDefinitionModel GetMethod(EntityKey key) => throw new InvalidOperationException();
        public CliTypeIdentity Resolve(StructuredMethodHeader header, int index) => throw new InvalidOperationException();
        public CliTypeIdentity Resolve(CilInstruction instruction, MethodInstanceModel? methodInstance) => throw new InvalidOperationException();
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic) => throw new InvalidOperationException();
    }

    private sealed class Steps(int candidates) : IByRefAggregateParameterFinder, IByRefBlockOriginTracker, IByRefAggregatePromotionAssembler
    {
        public ManagedByRefAggregatePromotionPlan Result { get; } = new([], []);
        public List<int> Tracked { get; } = [];

        public Dictionary<int, ManagedByRefAggregateParameterPlan> Find(StructuredMethodHeader header) =>
            Enumerable.Range(0, candidates).ToDictionary(index => index, _ => ByRefFixture.Scan().Candidates[0]);

        public void Track(ByRefOriginScan scan, ManagedByRefAggregatePromotionRequest request, StructuredBlockDefinition block) =>
            Tracked.Add(block.StartOffset);

        public ManagedByRefAggregatePromotionPlan Assemble(StructuredMethod method, ByRefOriginScan scan) => Result;
    }
}
