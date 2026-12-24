// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Elementwise;

internal interface IElementwiseHazardFinder
{
    // The pairs of arrays the vector loop needs to be different objects, or null
    // when the body names one array for both. The vector loop makes its stores in
    // order, each reading its value's elements just before it, then reads the
    // folds' elements, and the copies' once it ends.
    List<(CilInstruction, CilInstruction)>? Find(List<Store> stores, IEnumerable<Fold> folds, IEnumerable<Element> copies);
}
