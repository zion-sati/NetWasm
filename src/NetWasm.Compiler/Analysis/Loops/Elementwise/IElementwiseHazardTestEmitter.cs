// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Elementwise;

internal interface IElementwiseHazardTestEmitter
{
    // Branches to `scalar` where a hazard holds, with every array known not to be null.
    void Emit(ElementwiseVectorCode code, IEnumerable<ElementwiseHazard> hazards, CilOperand.BranchTarget scalar);
}
