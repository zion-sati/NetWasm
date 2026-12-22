// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Wasm.Emission.Values;
using NetWasm.Compiler.Wasm.Emission.Values.AggregateSsa;
using Xunit;
using static NetWasm.Compiler.Wasm.Tests.AggregateSsa.SsaFixtures;

namespace NetWasm.Compiler.Wasm.Tests.AggregateSsa;

public sealed class ManagedAggregateSsaPlannerTests
{
    private readonly Steps _steps = new();

    private ManagedAggregateSsaPlanner Planner() => new(_steps, _steps, _steps, _steps, _steps, _steps, _steps, _steps,
        _steps, _steps);

    private static ManagedAggregateSsaPlanningRequest Request(bool references = false) =>
        new(Diamond(), Analysis([Storage(Pair)], [], [])) { References = references };

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void HandsEachStepWhatTheEarlierOnesFound(bool references)
    {
        var request = Request(references);
        _steps.Storages = request.Analysis.Storages;
        _steps.Graph = Graph(request.Method);

        var plan = Planner().Plan(request);

        Assert.Same(_steps.Result, plan);
        Assert.Equal(references, _steps.RequireRead);
        var assembly = _steps.Assembly!;
        Assert.Same(_steps.Graph, assembly.Graph);
        Assert.Same(_steps.Storages, assembly.Storages);
        Assert.Equal(_steps.Inputs.Lanes, assembly.Lanes);
        Assert.Same(_steps.Values, assembly.Values);
        Assert.Same(_steps.Uses, assembly.Uses);
        Assert.Same(_steps.Simplified, assembly.Phis);
        Assert.Same(_steps.States.Entry, _steps.EntryStates);
        Assert.Same(_steps.States.Exit, _steps.ExitStates);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PlansNothingWithoutStorageOrWhereTheEntryIsABranchTarget(bool selected)
    {
        var request = Request();
        _steps.Graph = Graph(request.Method);
        if (selected)
        {
            _steps.Storages = request.Analysis.Storages;
            _steps.Graph = _steps.Graph with { Predecessors = _steps.Graph.Predecessors.SetItem(Id(0), [Id(3)]) };
        }

        Assert.Same(ManagedAggregateSsaPlan.Empty, Planner().Plan(request));
        Assert.Null(_steps.Assembly);
    }

    [Fact]
    public void RequiresItsArgumentsAndCollaborators()
    {
        var request = Request();

        Assert.Throws<ArgumentNullException>(() => Planner().Plan(null!));
        Assert.Throws<ArgumentNullException>(() => Planner().Plan(request with { Method = null! }));
        Assert.Throws<ArgumentNullException>(() => Planner().Plan(request with { Analysis = null! }));
        Assert.Throws<ArgumentNullException>(() => new ManagedAggregateSsaPlanner(null!, _steps, _steps, _steps, _steps, _steps, _steps, _steps, _steps, _steps));
        Assert.Throws<ArgumentNullException>(() => new ManagedAggregateSsaPlanner(_steps, null!, _steps, _steps, _steps, _steps, _steps, _steps, _steps, _steps));
        Assert.Throws<ArgumentNullException>(() => new ManagedAggregateSsaPlanner(_steps, _steps, null!, _steps, _steps, _steps, _steps, _steps, _steps, _steps));
        Assert.Throws<ArgumentNullException>(() => new ManagedAggregateSsaPlanner(_steps, _steps, _steps, null!, _steps, _steps, _steps, _steps, _steps, _steps));
        Assert.Throws<ArgumentNullException>(() => new ManagedAggregateSsaPlanner(_steps, _steps, _steps, _steps, null!, _steps, _steps, _steps, _steps, _steps));
        Assert.Throws<ArgumentNullException>(() => new ManagedAggregateSsaPlanner(_steps, _steps, _steps, _steps, _steps, null!, _steps, _steps, _steps, _steps));
        Assert.Throws<ArgumentNullException>(() => new ManagedAggregateSsaPlanner(_steps, _steps, _steps, _steps, _steps, _steps, null!, _steps, _steps, _steps));
        Assert.Throws<ArgumentNullException>(() => new ManagedAggregateSsaPlanner(_steps, _steps, _steps, _steps, _steps, _steps, _steps, null!, _steps, _steps));
        Assert.Throws<ArgumentNullException>(() => new ManagedAggregateSsaPlanner(_steps, _steps, _steps, _steps, _steps, _steps, _steps, _steps, null!, _steps));
        Assert.Throws<ArgumentNullException>(() => new ManagedAggregateSsaPlanner(_steps, _steps, _steps, _steps, _steps, _steps, _steps, _steps, _steps, null!));
    }

    private sealed class Steps : IAggregateSsaGraphBuilder, IAggregateSsaStorageSelector, IAggregateSsaInputCollector,
        IAggregateSsaLivenessFinder, IAggregateSsaValueNumberer, IAggregateSsaStateSolver, IAggregateSsaUsePlanner,
        IAggregateSsaPhiDrafter, IAggregateSsaPhiSimplifier, IAggregateSsaPlanAssembler
    {
        public AggregateSsaGraph Graph { get; set; } = null!;

        public ImmutableDictionary<ManagedAggregateStorageId, ManagedAggregateStorage> Storages { get; set; } =
            ImmutableDictionary<ManagedAggregateStorageId, ManagedAggregateStorage>.Empty;

        public AggregateSsaInputs Inputs { get; } = SsaFixtures.Inputs([Lane(0)]);

        public AggregateSsaValues Values { get; } = new(State((0, 0)),
            ImmutableDictionary<(StructuredBlockId, ManagedAggregateSsaLane), ManagedAggregateSsaValue>.Empty,
            ImmutableDictionary<(int, ManagedAggregateSsaLane), ManagedAggregateSsaValue>.Empty, []);

        public AggregateSsaStates States { get; } = new(SsaFixtures.States((0, State((0, 1)))), SsaFixtures.States((0, State((0, 2)))));

        public AggregateSsaUses Uses { get; } = new(ImmutableDictionary<int, ManagedAggregateSsaAccess>.Empty, [], []);

        public AggregateSsaPhis Simplified { get; } = new([], new Dictionary<ManagedAggregateSsaValue, ManagedAggregateSsaValue>());

        public ManagedAggregateSsaPlan Result { get; } = new([], [], [], [], [], [], [], [], []);

        public bool RequireRead { get; private set; }

        public AggregateSsaAssemblyRequest? Assembly { get; private set; }

        public ImmutableDictionary<StructuredBlockId, ImmutableDictionary<ManagedAggregateSsaLane, ManagedAggregateSsaValue>>? EntryStates { get; private set; }

        public ImmutableDictionary<StructuredBlockId, ImmutableDictionary<ManagedAggregateSsaLane, ManagedAggregateSsaValue>>? ExitStates { get; private set; }

        public AggregateSsaGraph Build(StructuredMethod method) => Graph;

        public ImmutableDictionary<ManagedAggregateStorageId, ManagedAggregateStorage> Select(
            ManagedAggregateValueAnalysis analysis, ImmutableDictionary<int, StructuredBlockId> blockByInstruction,
            bool requireRead)
        {
            RequireRead = requireRead;
            return Storages;
        }

        public AggregateSsaInputs Collect(ManagedAggregateValueAnalysis analysis,
            ImmutableDictionary<ManagedAggregateStorageId, ManagedAggregateStorage> storages) => Inputs;

        public IReadOnlyDictionary<StructuredBlockId, ImmutableHashSet<ManagedAggregateSsaLane>> Find(
            AggregateSsaGraph graph, AggregateSsaInputs inputs) =>
            new Dictionary<StructuredBlockId, ImmutableHashSet<ManagedAggregateSsaLane>>();

        public AggregateSsaValues Number(AggregateSsaGraph graph, AggregateSsaInputs inputs,
            IReadOnlyDictionary<StructuredBlockId, ImmutableHashSet<ManagedAggregateSsaLane>> liveIn) => Values;

        public AggregateSsaStates Solve(AggregateSsaGraph graph, AggregateSsaInputs inputs, AggregateSsaValues values) => States;

        public AggregateSsaUses Plan(AggregateSsaGraph graph, AggregateSsaInputs inputs, AggregateSsaValues values,
            ImmutableDictionary<StructuredBlockId, ImmutableDictionary<ManagedAggregateSsaLane, ManagedAggregateSsaValue>> entryStates)
        {
            EntryStates = entryStates;
            return Uses;
        }

        public ImmutableArray<ManagedAggregateSsaPhi> Draft(AggregateSsaGraph graph, AggregateSsaValues values,
            ImmutableDictionary<StructuredBlockId, ImmutableDictionary<ManagedAggregateSsaLane, ManagedAggregateSsaValue>> exitStates)
        {
            ExitStates = exitStates;
            return [];
        }

        public AggregateSsaPhis Simplify(ImmutableArray<ManagedAggregateSsaPhi> drafts) => Simplified;

        public ManagedAggregateSsaPlan Assemble(AggregateSsaAssemblyRequest request)
        {
            Assembly = request;
            return Result;
        }
    }
}
