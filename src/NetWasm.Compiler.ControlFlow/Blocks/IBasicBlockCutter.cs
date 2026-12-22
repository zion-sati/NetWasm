// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Blocks;

internal interface IBasicBlockCutter
{
    // Cuts the instructions before each leader.
    CutBlocks Cut(ImmutableArray<CilInstruction> instructions, bool[] leaders);
}
