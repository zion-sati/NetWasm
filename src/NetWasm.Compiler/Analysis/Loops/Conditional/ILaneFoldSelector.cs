// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

internal interface ILaneFoldSelector
{
    // The folds of a body that lanes of one kind compute, with every value of it and of others; null when they cannot.
    LaneFolds? Select(
        ElementwiseBody body,
        IReadOnlyList<Fold> folds,
        IReadOnlyList<ElementwiseNode> others,
        IReadOnlyDictionary<int, MarkedAddition> additions,
        ImmutableArray<CliValueKind> locals);
}
