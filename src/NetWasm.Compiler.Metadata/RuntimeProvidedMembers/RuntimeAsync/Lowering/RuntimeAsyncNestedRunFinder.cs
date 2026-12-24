// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal sealed class RuntimeAsyncNestedRunFinder : IRuntimeAsyncNestedRunFinder
{
    // C#'s `try { try { } finally { } await ...; }`, which Roslyn's IL starts at one offset: the enclosing block's
    // dispatch reaches awaits outside them, so it runs before they start. Such blocks, innermost last, each start at a
    // label of their own after the enclosing dispatch, and one that holds awaits is a point of its own, entered as any
    // protected block is. Blocks that hold the same awaits share a start. Nested blocks hold no more awaits than the ones
    // around them, so only the innermost may hold none.
    public ImmutableDictionary<int, ImmutableArray<RuntimeAsyncProtectedRun>> Find(
        CilMethodBody body, ImmutableArray<RuntimeAsyncSite> sites, ImmutableArray<RuntimeAsyncPoint> points)
    {
        var nested = ImmutableDictionary.CreateBuilder<int, ImmutableArray<RuntimeAsyncProtectedRun>>();
        var offsets = RuntimeAsyncSiteOffsets.Of(sites);
        var protectedStarts = points.Where(point => point.IsProtected).Select(point => point.Start).ToHashSet();
        foreach (var byStart in body.ExceptionRegions
            .Select((region, index) => (Region: region, Index: index))
            .GroupBy(pair => pair.Region.TryOffset))
        {
            var start = byStart.Key;
            if (!protectedStarts.Contains(start)) continue;
            // A block's awaits are a run of the method's, which are in offset order: their count names them.
            var runs = new List<(int Length, List<int> Regions, int Awaits)>();
            foreach (var group in byStart.GroupBy(pair => pair.Region.TryLength).OrderByDescending(group => group.Key))
            {
                var awaits = RuntimeAsyncSiteOffsets.Count(offsets, start, start + group.Key);
                if (runs.Count != 0 && runs[^1].Awaits == awaits)
                {
                    runs[^1].Regions.AddRange(group.Select(pair => pair.Index));
                    continue;
                }
                runs.Add((group.Key, [.. group.Select(pair => pair.Index)], awaits));
            }
            if (runs.Count < 2) continue;
            nested[start] = [.. runs.Skip(1).Select(run => new RuntimeAsyncProtectedRun(
                run.Awaits == 0 ? null : new RuntimeAsyncPoint(start, start + run.Length - 1, true, start),
                new CilBodyLabel(),
                [.. run.Regions]))];
        }
        return nested.ToImmutable();
    }
}
