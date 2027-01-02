// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.BlockLayout;

internal interface IRegionTreeReader
{
    // The method's blocks, with the outermost exception regions among them, and in the parts of each those inside it. In
    // order, and none beside another shares a block with it.
    BlockRange Read(ControlFlowGraph graph);
}
