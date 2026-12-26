// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.ValueSets.Reach;

internal interface IBlockOpener
{
    // One of the block's parts runs: what it adds joins the flow, and what comes after it runs once the part ends.
    void Open(ValueFlowMethod method, int block, int part);
}
