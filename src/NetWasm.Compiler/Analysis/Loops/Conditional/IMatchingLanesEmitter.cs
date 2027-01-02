// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops.Elementwise;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

internal interface IMatchingLanesEmitter
{
    // Pushes the value's lanes, 0 for those whose bits are not set in the vector local mask; all of them when it is below 0.
    void Emit(ElementwiseVectorCode code, ElementwiseNode value, int mask);
}
