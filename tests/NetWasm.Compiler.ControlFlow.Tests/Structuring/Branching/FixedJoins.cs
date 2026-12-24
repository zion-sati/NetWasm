// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structuring;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring.Branching;

// The join each test gives for several starts, and what it was asked.
internal sealed class FixedJoins(int? join) : ICommonReachableBlockFinder
{
    public List<(string Starts, int? Stop, string Allowed)> Searches { get; } = [];

    public int? Find(ControlFlowStructuringState state, int first, int second, int? stop, ImmutableHashSet<int> allowed) =>
        throw new InvalidOperationException();

    public int? Find(ControlFlowStructuringState state, int[] starts, int? stop, ImmutableHashSet<int> allowed)
    {
        Searches.Add((string.Join(",", starts), stop, string.Join(",", allowed.Order())));
        return join;
    }
}
