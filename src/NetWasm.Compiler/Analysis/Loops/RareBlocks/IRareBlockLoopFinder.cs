// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.RareBlocks;

internal interface IRareBlockLoopFinder
{
    // The body's loops whose rare blocks can go behind them, or null where there is none.
    RareBlockLoops? Find(CilMethodBody body);
}
