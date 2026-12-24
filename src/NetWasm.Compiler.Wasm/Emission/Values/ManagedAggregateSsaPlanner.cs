// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Wasm.Emission.Values.AggregateSsa;

namespace NetWasm.Compiler.Wasm.Emission.Values;

// Puts the lanes of the selected aggregate storages into static single assignment form.
internal sealed class ManagedAggregateSsaPlanner(
    IAggregateSsaGraphBuilder graphs,
    IAggregateSsaStorageSelector selector,
    IAggregateSsaInputCollector collector,
    IAggregateSsaLivenessFinder liveness,
    IAggregateSsaValueNumberer numberer,
    IAggregateSsaStateSolver solver,
    IAggregateSsaUsePlanner uses,
    IAggregateSsaPhiDrafter drafter,
    IAggregateSsaPhiSimplifier simplifier,
    IAggregateSsaPlanAssembler assembler) : IManagedAggregateSsaPlanner
{
    private readonly IAggregateSsaGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly IAggregateSsaStorageSelector _selector = selector ?? throw new ArgumentNullException(nameof(selector));
    private readonly IAggregateSsaInputCollector _collector = collector ?? throw new ArgumentNullException(nameof(collector));
    private readonly IAggregateSsaLivenessFinder _liveness = liveness ?? throw new ArgumentNullException(nameof(liveness));
    private readonly IAggregateSsaValueNumberer _numberer = numberer ?? throw new ArgumentNullException(nameof(numberer));
    private readonly IAggregateSsaStateSolver _solver = solver ?? throw new ArgumentNullException(nameof(solver));
    private readonly IAggregateSsaUsePlanner _uses = uses ?? throw new ArgumentNullException(nameof(uses));
    private readonly IAggregateSsaPhiDrafter _drafter = drafter ?? throw new ArgumentNullException(nameof(drafter));
    private readonly IAggregateSsaPhiSimplifier _simplifier = simplifier ?? throw new ArgumentNullException(nameof(simplifier));
    private readonly IAggregateSsaPlanAssembler _assembler = assembler ?? throw new ArgumentNullException(nameof(assembler));

    public ManagedAggregateSsaPlan Plan(ManagedAggregateSsaPlanningRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Method);
        ArgumentNullException.ThrowIfNull(request.Analysis);

        var graph = _graphs.Build(request.Method);
        var storages = _selector.Select(request.Analysis, graph.BlockByInstruction, request.References);
        // A method whose entry is also a branch target has no place for the initial values.
        if (storages.IsEmpty || !graph.Predecessors[graph.Entry].IsEmpty)
        {
            return ManagedAggregateSsaPlan.Empty;
        }

        var inputs = _collector.Collect(request.Analysis, storages);
        var liveIn = _liveness.Find(graph, inputs);
        var values = _numberer.Number(graph, inputs, liveIn);
        var states = _solver.Solve(graph, inputs, values);
        var uses = _uses.Plan(graph, inputs, values, states.Entry);
        var phis = _simplifier.Simplify(_drafter.Draft(graph, values, states.Exit));
        return _assembler.Assemble(new(graph, storages, inputs.Lanes, values, uses, phis,
            request.Analysis.RootDependencies));
    }
}
