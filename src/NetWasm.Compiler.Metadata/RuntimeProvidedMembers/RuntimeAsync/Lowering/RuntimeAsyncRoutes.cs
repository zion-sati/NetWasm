// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

// How the dispatch reaches each await: each await's enclosing points, outermost first, and, per point, the awaits it
// holds with each one's place in that chain.
internal sealed record RuntimeAsyncRoutes(
    ImmutableArray<RuntimeAsyncSite> Sites,
    ImmutableArray<RuntimeAsyncPoint> Points,
    IReadOnlyList<IReadOnlyList<int>> Chains,
    IReadOnlyDictionary<RuntimeAsyncPoint, IReadOnlyList<(int Site, int Position)>> Held,
    IReadOnlyDictionary<int, CilBodyLabel> Labels)
{
    // The dispatch at the method's start: every await, each to where it goes from there.
    public IReadOnlyList<(int State, CilBodyLabel Target)> AtStart() =>
        [.. Sites.Select((site, index) => (site.Number, Next(index, 0)))];

    // The dispatch at a point: its own awaits, each to where it goes from there.
    public IReadOnlyList<(int State, CilBodyLabel Target)> At(RuntimeAsyncPoint point) =>
        [.. Held[point].Select(entry => (Sites[entry.Site].Number, Next(entry.Site, entry.Position + 1)))];

    // Where the dispatch goes for the await from a place in its chain: the next point in, or the await's resume point.
    private CilBodyLabel Next(int site, int position)
    {
        var chain = Chains[site];
        if (position == chain.Count) return Sites[site].Resume;
        var point = Points[chain[position]];
        return point.IsProtected ? point.Entry : Labels[point.Head];
    }
}
