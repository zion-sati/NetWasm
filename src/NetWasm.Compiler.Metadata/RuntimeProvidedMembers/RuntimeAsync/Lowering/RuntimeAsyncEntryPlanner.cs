// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal sealed class RuntimeAsyncEntryPlanner : IRuntimeAsyncEntryPlanner
{
    public RuntimeAsyncEntries Plan(
        CilMethodBody body,
        ImmutableArray<RuntimeAsyncPoint> points,
        ImmutableDictionary<int, ImmutableArray<RuntimeAsyncProtectedRun>> nestedRuns,
        IReadOnlyDictionary<int, CilBodyLabel> labels)
    {
        var first = body.Instructions[0].Offset;
        var start = labels[first];
        var loopAt = points.ToDictionary(point => point.Head);
        // A branch back to where nested protected blocks start comes from inside the innermost of them (the only way in
        // from outside is a leave, to the outermost start), so it goes to the innermost one's start.
        var innermostStarts = nestedRuns.ToDictionary(pair => labels[pair.Key],
            pair => (Label: pair.Value[^1].Start, Start: pair.Key,
                End: pair.Key + pair.Value[^1].Regions.Min(index => body.ExceptionRegions[index].TryLength)));
        var runStarts = nestedRuns.Values.SelectMany(runs => runs)
            .SelectMany(run => run.Regions.Select(region => (Region: region, run.Start)))
            .ToDictionary(pair => pair.Region, pair => pair.Start);
        if (loopAt.TryGetValue(first, out var opening) && opening.IsProtected) start = opening.Entry;
        // A body that opens with a protected block (SemaphoreSlim.WaitUntilCountOrTimeoutAsync's try around its first
        // call) is entered at that block's start by falling into it: the dispatch, inside the lowering's own protected
        // block, branches to a nop before it rather than into it.
        CilBodyLabel? bodyEntry = null;
        if (start == labels[first] && body.ExceptionRegions.Any(region => region.TryOffset == first))
        {
            bodyEntry = new CilBodyLabel();
            start = bodyEntry;
        }
        return new(start, bodyEntry, loopAt, innermostStarts, nestedRuns, runStarts);
    }
}
