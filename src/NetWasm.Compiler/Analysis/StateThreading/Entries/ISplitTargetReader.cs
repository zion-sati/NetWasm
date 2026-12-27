// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.StateThreading.Entries;

internal interface ISplitTargetReader
{
    // Where code outside the block's part branches to reach it.
    CodeLabel Read(RegionSplit split, int block);
}
