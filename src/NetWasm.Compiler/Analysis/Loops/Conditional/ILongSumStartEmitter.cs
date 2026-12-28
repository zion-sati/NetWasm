// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops.Elementwise;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

internal interface ILongSumStartEmitter
{
    // Branches to LaneFoldCode.Restart unless the long local lies so far inside its range that adding terms whose sums all lie
    // between -2^62 and 2^62 cannot overflow.
    void Emit(ElementwiseVectorCode code, int local);
}
