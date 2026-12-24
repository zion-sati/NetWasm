// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Blocks;

internal interface IReachableBlockFinder
{
    // The blocks control can reach from the entry, the live tries' handlers and filters included.
    ImmutableHashSet<int> Find(CilMethodBody body, CutBlocks blocks, ImmutableArray<int>[] successors);
}
