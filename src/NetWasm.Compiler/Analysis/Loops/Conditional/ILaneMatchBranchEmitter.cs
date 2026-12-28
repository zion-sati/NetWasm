// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

internal interface ILaneMatchBranchEmitter
{
    // Emits what the loop needs ahead of it, and returns the code in it that branches to target when all the comparisons hold
    // in any one lane.
    ImmutableArray<CilInstruction> Emit(ElementwiseVectorCode code, IReadOnlyList<LaneComparison> comparisons, CilOperand.BranchTarget target);
}
