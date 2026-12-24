// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Blocks;

internal interface IBlockSuccessorFinder
{
    // Per block, the blocks control goes to without an exception.
    ImmutableArray<int>[] Find(CilMethodBody methodBody, CutBlocks blocks);
}
