// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.NullChecks;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Loops.InvariantSlots;

internal sealed class UnprovenSlotAccessFilter(IObjectNullCheckPlanner? objects, IByRefNullCheckPlanner? addresses) : IUnprovenSlotAccessFilter
{
    public void Filter(ValidatedControlFlowGraph controlFlow, List<CheckedSlotAccess> accesses)
    {
        var instructions = controlFlow.Graph.MethodBody.Instructions;
        var proven = new HashSet<int>();
        if (accesses.Any(static access => !access.Address)) proven.UnionWith(objects!.Plan(controlFlow));
        if (accesses.Any(static access => access.Address)) proven.UnionWith(addresses!.Plan(controlFlow));
        accesses.RemoveAll(access => proven.Contains(instructions[access.Index].Offset));
    }
}
