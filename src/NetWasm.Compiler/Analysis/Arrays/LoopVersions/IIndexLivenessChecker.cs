// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Arrays.LoopVersions;

internal interface IIndexLivenessChecker
{
    // Whether a path from the loop's exits reads its index before writing it. A path back into the loop, as an
    // enclosing loop's takes, reads it at the guard unless the initialization writes it first.
    bool Check(ControlFlowGraph graph, ArrayLoopInduction loop);
}
