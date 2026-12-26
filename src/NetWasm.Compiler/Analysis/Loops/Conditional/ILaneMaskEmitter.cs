// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops.Elementwise;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

internal interface ILaneMaskEmitter
{
    // Pushes a vector with every bit of a lane set where the comparison holds, and clear elsewhere.
    void Emit(ElementwiseVectorCode code, LaneComparison comparison);
}
