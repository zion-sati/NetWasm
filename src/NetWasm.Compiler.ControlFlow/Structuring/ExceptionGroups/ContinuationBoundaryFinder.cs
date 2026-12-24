// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;

internal sealed class ContinuationBoundaryFinder : IContinuationBoundaryFinder
{
    public int[] Find(ExceptionGroupTree tree, ExceptionGroupSource[] children)
    {
        var boundaries = new int[children.Length];
        // Per scope, the child met last: where its try starts and its own boundary.
        var following = new Dictionary<ExceptionScope, (int Start, int Boundary)>();
        for (var index = children.Length - 1; index >= 0; index--)
        {
            var start = children[index].TryOffset;
            var scope = tree.Placements[children[index]].Scope;
            boundaries[index] = !following.TryGetValue(scope, out var next) ? scope.End
                : next.Start > start ? next.Start
                : next.Boundary;
            following[scope] = (start, boundaries[index]);
        }
        return boundaries;
    }
}
