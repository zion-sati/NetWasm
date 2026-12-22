// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Arrays.LoopVersions;

internal interface ILoopCheckScanner
{
    // The checks of the loop's body; only a local the loop leaves alone can be tested before it.
    LoopCheckSet Scan(
        ValidatedControlFlowGraph controlFlow, ArrayLoopInduction loop, LoopChanges changes, DerivedSums derived);
}
