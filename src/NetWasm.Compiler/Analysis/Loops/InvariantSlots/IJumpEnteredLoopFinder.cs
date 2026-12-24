// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.InvariantSlots;

internal interface IJumpEnteredLoopFinder
{
    // The loops of the shape whose copy fits the budget. `indices` maps each offset to its instruction's index.
    IReadOnlyList<ShapedLoop> Find(ImmutableArray<CilInstruction> instructions, IReadOnlyDictionary<int, int> indices, int copyBudget);
}
