// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.ValueSets.Reach;

internal interface IBranchFollower
{
    // The block ends: the ones after it that its branch can reach run.
    void Follow(ValueFlowMethod method, int block);
}
