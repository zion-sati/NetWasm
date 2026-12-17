// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Arrays;

// Each planner's proven accesses and index checks, together.
internal sealed class ArrayBoundsCheckEliminationPlanners(IReadOnlyList<IArrayBoundsCheckEliminationPlanner> planners)
    : IArrayBoundsCheckEliminationPlanner
{
    private readonly IReadOnlyList<IArrayBoundsCheckEliminationPlanner> _planners = planners ??
        throw new ArgumentNullException(nameof(planners));

    public ImmutableHashSet<int> Plan(ValidatedControlFlowGraph controlFlow)
    {
        ArgumentNullException.ThrowIfNull(controlFlow);
        var proven = ImmutableHashSet.CreateBuilder<int>();
        foreach (var planner in _planners) proven.UnionWith(planner.Plan(controlFlow));
        return proven.ToImmutable();
    }
}
