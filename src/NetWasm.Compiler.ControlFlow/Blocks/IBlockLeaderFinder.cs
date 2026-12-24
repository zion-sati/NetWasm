// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Blocks;

internal interface IBlockLeaderFinder
{
    // Marks the offsets that start a block; a branch target that is no instruction boundary is invalid.
    bool[] Find(CilMethodBody methodBody, int endOffset);
}
