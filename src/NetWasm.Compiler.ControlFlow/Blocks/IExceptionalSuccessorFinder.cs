// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Blocks;

internal interface IExceptionalSuccessorFinder
{
    // Per block, the handler and filter entries an exception in the block can reach first.
    ImmutableArray<int>[] Find(CilMethodBody methodBody, CutBlocks blocks);
}
