// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.Loops.Elementwise;

internal interface IElementwiseHazardFinder
{
    // What must not hold when the vector loop runs, or null when it cannot keep the order of the loop's accesses.
    List<ElementwiseHazard>? Find(List<Store> stores, List<Fold> folds, Dictionary<int, Element> copies);
}
