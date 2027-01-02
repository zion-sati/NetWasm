// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Loops.InvariantSlots;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.FlagVersioning;

internal interface IVersionedLoopFinder
{
    // The loops a copy can be put ahead of, by their heads and each head's largest first. `indices` maps each offset to its
    // instruction's index.
    IReadOnlyList<ShapedLoop> Find(ImmutableArray<CilInstruction> instructions, IReadOnlyDictionary<int, int> indices, int copyBudget);
}
