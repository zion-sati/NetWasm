// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection.Continuations;

internal interface ICleanupEndFinder
{
    // For each region, the blocks ending in endfinally whose endfinally lies in its handler, when it is a cleanup, and in
    // no shorter cleanup handler.
    IReadOnlyList<IReadOnlyList<BasicBlock>> Find(ImmutableArray<CilExceptionRegion> regions, IReadOnlyList<BasicBlock> blocks);
}
