// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Arrays;

internal interface ILoopBoundArrayFinder
{
    // For each loop, the local of the array whose length bounds it, or -1.
    ImmutableArray<int> Find(ValidatedControlFlowGraph controlFlow, ImmutableArray<ArrayLoopInduction> loops, DominatorTree dominators);
}
