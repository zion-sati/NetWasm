// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

internal interface ILaneMatchBranchEmitter
{
    // Branches to target when the comparison holds in any lane.
    void Emit(ElementwiseVectorCode code, LaneComparison comparison, CilOperand.BranchTarget target);
}
