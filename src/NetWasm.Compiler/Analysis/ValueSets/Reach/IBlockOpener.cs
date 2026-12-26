// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.ValueSets.Reach;

internal interface IBlockOpener
{
    // The block runs: what it adds joins the flow.
    void Open(ValueFlowMethod method, int block);
}
