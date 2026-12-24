// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.ControlFlow.Structuring.Branching;

internal sealed class ReachedDispatcherFinder(IReachableBlockFinder reachableBlocks) : IReachedDispatcherFinder
{
    private readonly IReachableBlockFinder _reachableBlocks = reachableBlocks ??
        throw new ArgumentNullException(nameof(reachableBlocks));

    public ImmutableHashSet<int>? Find(
        ControlFlowStructuringState state,
        ConditionalArms arms,
        int? join,
        ImmutableHashSet<int> allowed) =>
        join is int block &&
        state.DispatchersByNode.TryGetValue(block, out var dispatcher) &&
        (_reachableBlocks.Find(state, arms.WhenTrue, block, allowed).Any(dispatcher.Contains) ||
            _reachableBlocks.Find(state, arms.WhenFalse, block, allowed).Any(dispatcher.Contains))
            ? dispatcher
            : null;
}
