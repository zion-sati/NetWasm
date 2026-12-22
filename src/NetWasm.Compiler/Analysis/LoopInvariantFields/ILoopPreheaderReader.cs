// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.LoopInvariantFields;

internal interface ILoopPreheaderReader
{
    // The one block that enters the loop, where it does nothing else after its last instruction's jump; null when
    // there is none.
    BasicBlock? Read(ControlFlowGraph graph, ImmutableHashSet<int> loop);
}
