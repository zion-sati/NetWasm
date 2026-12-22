// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.LeaveChains;

internal sealed class ExceptionScopeFinder : IExceptionScopeFinder
{
    public ExceptionScopes Find(ImmutableArray<CilExceptionRegion> regions)
    {
        var ranges = regions
            .SelectMany(region => new[]
            {
                new ScopeRange(region.TryOffset, region.TryOffset + region.TryLength),
                new ScopeRange(region.HandlerOffset, region.HandlerOffset + region.HandlerLength),
            })
            .Distinct()
            .OrderBy(scope => scope.Start)
            .ThenByDescending(scope => scope.End)
            .ToArray();
        var parents = new int[ranges.Length];
        var depths = new int[ranges.Length];
        var open = new Stack<int>();
        for (var index = 0; index < ranges.Length; index++)
        {
            while (open.Count > 0 && !ranges[open.Peek()].Holds(ranges[index])) open.Pop();
            parents[index] = open.Count > 0 ? open.Peek() : -1;
            depths[index] = open.Count;
            open.Push(index);
        }
        return new ExceptionScopes(ranges, parents, depths);
    }
}
