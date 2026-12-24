// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection.Continuations;

internal interface IFilterBlockFinder
{
    // For each region, the given blocks that start in its filter, in the order they are given; none without a filter.
    IReadOnlyList<IReadOnlyList<BasicBlock>> Find(ImmutableArray<CilExceptionRegion> regions, IReadOnlyList<BasicBlock> blocks);
}
