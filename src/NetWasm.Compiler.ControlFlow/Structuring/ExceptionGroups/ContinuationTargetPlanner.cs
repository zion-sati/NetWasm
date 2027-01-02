// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;

namespace NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;

internal sealed class ContinuationTargetPlanner(
    IInternalLoopFinder loops,
    IContinuationExtentFinder continuationExtents) : IContinuationTargetPlanner
{
    private readonly IInternalLoopFinder _loops = loops ?? throw new ArgumentNullException(nameof(loops));
    private readonly IContinuationExtentFinder _continuationExtents = continuationExtents ?? throw new ArgumentNullException(nameof(continuationExtents));

    public ContinuationTarget[] Plan(ExceptionGroupInputs inputs, ExceptionGroupSource group, int continuationBoundary)
    {
        var graph = inputs.State.Graph;
        var placement = inputs.Tree.Placements.GetValueOrDefault(group);
        // A group laid out as a part of its parent's protected code has no sequence to fall through into: its
        // first continuation runs inside it.
        var isPart = inputs.IsPart(group);
        // A leave on through its parent, to one of the parent's own leave targets, goes on in the parent's continuation: this
        // group's has no code. A copy here would be of code outside the parent, and nothing would run it.
        var passedOn = placement is null ? [] : inputs.LeaveTargets[placement.Parent];
        return [.. inputs.LeaveTargets[group].Select(Target)];

        ContinuationTarget Target(int target, int index)
        {
            var loop = _loops.Find(inputs, group, target);
            // The first continuation goes on where the region falls out to, so one to a block inside the loop may stay
            // empty. The loop's exit needs an explicit break, and its next step an explicit continue: where the region
            // stands in an arm in the loop, it falls out to the code after the arms.
            var block = graph.GetBlockAtOffset(target).Index;
            var fallsIntoLoop = index == 0 && !isPart && loop is not null && loop.Exit != block && loop.Continue != block;
            return new(target, loop, fallsIntoLoop || passedOn.Contains(target) ? null : End(target));
        }

        // A leave from the scope its parent holds it in to a target in that scope runs on in the scope: code after the scope
        // is reached only by leaving the parent, which the parent's own continuations do.
        int End(int target)
        {
            var outerEnd = placement is { Scope: var scope } && target >= scope.Start && target < scope.End
                ? scope.End
                : inputs.MethodEnd;
            return _continuationExtents.End(graph, [target], group.Extent, continuationBoundary, outerEnd);
        }
    }
}
