// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.ControlFlow.Blocks;

// Each block's predecessors, in the order of their sources, of its successors.
internal static class BlockEdgeInversion
{
    public static ImmutableArray<int>[] Invert(ImmutableArray<int>[] successors)
    {
        var counts = new int[successors.Length];
        foreach (var targets in successors)
        {
            foreach (var target in targets) counts[target]++;
        }
        var builders = new ImmutableArray<int>.Builder?[successors.Length];
        for (var source = 0; source < successors.Length; source++)
        {
            foreach (var target in successors[source])
            {
                (builders[target] ??= ImmutableArray.CreateBuilder<int>(counts[target])).Add(source);
            }
        }
        var predecessors = new ImmutableArray<int>[successors.Length];
        for (var block = 0; block < successors.Length; block++)
        {
            predecessors[block] = builders[block] is { } builder ? builder.MoveToImmutable() : [];
        }
        return predecessors;
    }
}
