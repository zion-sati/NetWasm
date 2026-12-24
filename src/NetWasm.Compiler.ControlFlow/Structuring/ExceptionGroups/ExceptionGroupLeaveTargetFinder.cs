// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;

namespace NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;

// Children first: one pass over the groups in which each reads its own code and takes from its children the targets that
// leave it too.
internal sealed class ExceptionGroupLeaveTargetFinder(INormalLeaveTargetFinder leaveTargets) : IExceptionGroupLeaveTargetFinder
{
    private readonly INormalLeaveTargetFinder _leaveTargets = leaveTargets ?? throw new ArgumentNullException(nameof(leaveTargets));

    public IReadOnlyDictionary<ExceptionGroupSource, int[]> Find(ControlFlowStructuringState state, ExceptionGroupTree tree)
    {
        var found = new Dictionary<ExceptionGroupSource, int[]>(tree.Groups.Count);
        var pending = new Stack<(ExceptionGroupSource Group, bool ChildrenDone)>();
        foreach (var group in tree.TopLevel) pending.Push((group, false));
        while (pending.TryPop(out var item))
        {
            var children = tree.Children[item.Group];
            if (!item.ChildrenDone)
            {
                pending.Push((item.Group, true));
                foreach (var child in children) pending.Push((child, false));
                continue;
            }
            found[item.Group] = _leaveTargets.Find(state, item.Group.Regions,
            [
                .. children.Select(child => new NestedLeaveTargets(
                    child,
                    tree.Placements[child].Scope.Kind != ExceptionScopeKind.Protected,
                    found[child])),
            ]);
        }
        return found;
    }
}
