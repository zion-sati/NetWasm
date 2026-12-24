// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.NullChecks;

internal interface INonNullReferenceFinder
{
    // The offsets of the body's instructions whose object reference cannot be null.
    ImmutableHashSet<int> Find(CilMethodBody body);
}

// Adapts the object null-check planner to a body: builds its graph, validates its stack and plans.
internal sealed class NonNullReferenceFinder(
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks,
    IObjectNullCheckPlanner planner) : INonNullReferenceFinder
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly IObjectNullCheckPlanner _planner = planner ?? throw new ArgumentNullException(nameof(planner));

    public ImmutableHashSet<int> Find(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        return _planner.Plan(_stacks.Validate(_graphs.Build(body)));
    }
}
