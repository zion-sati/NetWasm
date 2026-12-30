// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;

// What building a method's groups reads: their tree, the groups whose protected code is structured as one range, each
// group's normal leave targets, and where the method ends.
internal sealed record ExceptionGroupInputs(
    ControlFlowStructuringState State,
    ExceptionGroupTree Tree,
    IReadOnlySet<ExceptionGroupSource> OneRangeGroups,
    IReadOnlyDictionary<ExceptionGroupSource, int[]> LeaveTargets,
    int MethodEnd)
{
    // Whether the group is laid out as a part of its parent's protected code, not in a sequence with the code after it.
    public bool IsPart(ExceptionGroupSource group) =>
        Tree.Placements.TryGetValue(group, out var placement) &&
        placement.Scope.Kind == ExceptionScopeKind.Protected &&
        !OneRangeGroups.Contains(placement.Parent);
}
