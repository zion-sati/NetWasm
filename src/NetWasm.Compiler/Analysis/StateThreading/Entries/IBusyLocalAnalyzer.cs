// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.StateThreading.Entries;

internal interface IBusyLocalAnalyzer
{
    // The handler's locals that may hold something for it to do where each block starts.
    IReadOnlyDictionary<int, IReadOnlySet<int>> Analyze(ControlFlowGraph graph, IdleHandler handler);
}
