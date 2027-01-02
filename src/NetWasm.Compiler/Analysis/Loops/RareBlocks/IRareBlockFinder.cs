// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Loops.RareBlocks;

internal interface IRareBlockFinder
{
    // The loop's rare blocks, or null when it has none that can go behind it. handlers says which instructions are in one.
    RareBlockLoop? Find(MethodBranchLayout layout, bool[] handlers, RoslynLoop loop);
}
