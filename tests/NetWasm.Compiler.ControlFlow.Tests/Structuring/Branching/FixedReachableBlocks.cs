// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structuring;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring.Branching;

// The blocks each test gives as reachable from a start, the start alone otherwise, and the searches made.
internal sealed class FixedReachableBlocks(Dictionary<int, ImmutableHashSet<int>> reachable) : IReachableBlockFinder
{
    public List<(int Start, int? Stop, string Allowed)> Searches { get; } = [];

    public ImmutableHashSet<int> Find(ControlFlowStructuringState state, int start, int? stop, ImmutableHashSet<int> allowed)
    {
        Searches.Add((start, stop, string.Join(",", allowed.Order())));
        return reachable.GetValueOrDefault(start) ?? [start];
    }

    public ImmutableHashSet<int> Find(ControlFlowGraph graph, int entry, ImmutableHashSet<int> allowed) =>
        throw new InvalidOperationException();

    public ImmutableHashSet<int> Find(ControlFlowGraph graph, int entry, ImmutableHashSet<int> stops, ImmutableHashSet<int> allowed) =>
        throw new InvalidOperationException();
}
