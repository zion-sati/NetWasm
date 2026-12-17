// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;

namespace NetWasm.Compiler.ControlFlow;

/// <summary>
/// The set of every block of a graph, as the reachable blocks of nearly every method are. Graphs with up to
/// <see cref="SharedLimit"/> blocks share one set for their block count, which nothing changes; a larger graph gets its
/// own, so the shared sets stay a few kilobytes whatever block counts a program has.
/// </summary>
internal static class EveryBlock
{
    internal const int SharedLimit = 64;

    private static readonly ImmutableHashSet<int>?[] s_shared = new ImmutableHashSet<int>?[SharedLimit + 1];

    internal static ImmutableHashSet<int> Of(int blockCount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(blockCount);
        if (blockCount > SharedLimit) return [.. Enumerable.Range(0, blockCount)];
        if (Volatile.Read(ref s_shared[blockCount]) is { } shared) return shared;
        ImmutableHashSet<int> made = [.. Enumerable.Range(0, blockCount)];
        Volatile.Write(ref s_shared[blockCount], made);
        return made;
    }
}
