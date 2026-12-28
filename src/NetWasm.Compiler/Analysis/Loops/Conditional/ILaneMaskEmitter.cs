// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Analysis.Loops.Elementwise;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

internal interface ILaneMaskEmitter
{
    // Pushes a vector with every bit of a lane set where all the comparisons hold, and clear elsewhere.
    void Emit(ElementwiseVectorCode code, IReadOnlyList<LaneComparison> comparisons);
}
