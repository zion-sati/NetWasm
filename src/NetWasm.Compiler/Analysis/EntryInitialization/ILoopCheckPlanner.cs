// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.EntryInitialization;

internal interface ILoopCheckPlanner
{
    // Checks that run once before a loop rather than on each of its iterations: what replaces the branch they go before,
    // by its offset. Given the access each block's paths reach first.
    IReadOnlyDictionary<int, List<CilInstruction>> Plan(
        ControlFlowGraph graph, DepthFirstWalk walk, IReadOnlyList<CilInstruction?> first);
}
