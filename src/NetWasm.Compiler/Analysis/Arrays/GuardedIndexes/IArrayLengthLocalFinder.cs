// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Arrays.GuardedIndexes;

internal interface IArrayLengthLocalFinder
{
    // The int locals that hold an array's length, by local.
    IReadOnlyDictionary<int, ArrayLengthLocal> Find(ValidatedControlFlowGraph controlFlow, HeldSlots slots, DominatorTree dominators);
}
