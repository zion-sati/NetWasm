// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Analysis.Loops.InvariantSlots;

namespace NetWasm.Compiler.Analysis.Loops.CheckedSpans;

internal interface ICheckedSpanAccessFinder
{
    // Each loop's accesses of spans that it leaves alone, by the loop's head. A loop without one is left out.
    IReadOnlyDictionary<int, ImmutableArray<CheckedSpanAccess>> Find(
        CilMethodBody body, MethodBranchLayout layout, IReadOnlyList<ShapedLoop> loops);
}
