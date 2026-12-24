// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

// The branch table of a dispatcher worth one: a case for each exit and block, in the order the blocks are laid out, each
// entered by the table's target-indexed branch, with the targets no case answers sent past the last case.
internal sealed class DispatcherBranchTablePlanner(
    IDispatcherBlockOrderer blocks,
    IDispatcherTableAdmission admission,
    IDispatcherTransitionPlanner transitions) : IDispatcherBranchTablePlanner
{
    private readonly IDispatcherBlockOrderer _blocks = blocks ?? throw new ArgumentNullException(nameof(blocks));
    private readonly IDispatcherTableAdmission _admission = admission ?? throw new ArgumentNullException(nameof(admission));
    private readonly IDispatcherTransitionPlanner _transitions = transitions ?? throw new ArgumentNullException(nameof(transitions));

    public DispatcherBranchTablePlan? Plan(StructuredDispatcher dispatcher)
    {
        ArgumentNullException.ThrowIfNull(dispatcher);

        var order = _blocks.Order(dispatcher.Blocks);
        var candidates = dispatcher.Exits
            .Select(exit => new DispatcherCandidate(exit.Target.Value, exit, null))
            .Concat(order.Blocks.Select(block => new DispatcherCandidate(
                block.Occurrence.Block.Value,
                null,
                block)))
            .ToImmutableArray();
        if (!_admission.Admits(dispatcher, candidates, order.IsAcyclic))
        {
            return null;
        }

        var indices = new Dictionary<int, int>();
        for (var index = 0; index < candidates.Length; index++)
        {
            if (!indices.TryAdd(candidates[index].Target, index))
            {
                return null;
            }
        }

        var maximumTarget = candidates.Max(candidate => candidate.Target);
        var defaultDepth = checked((uint)candidates.Length);
        var targets = Enumerable.Repeat(
            defaultDepth,
            checked(maximumTarget + 1)).ToArray();
        for (var index = 0; index < candidates.Length; index++)
        {
            targets[candidates[index].Target] = checked(
                (uint)(candidates.Length - index - 1));
        }

        var cases = candidates
            .Select((candidate, index) => new DispatcherCasePlan(
                candidate.Target,
                candidate.Exit,
                candidate.Block,
                _transitions.Plan(candidate.Block?.WhenTrue, index, candidates, indices),
                _transitions.Plan(candidate.Block?.WhenFalse, index, candidates, indices)))
            .ToImmutableArray();
        return new DispatcherBranchTablePlan(cases, [.. targets]);
    }
}
