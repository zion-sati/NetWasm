// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.Expansion;

internal interface IBranchTargetRemapper
{
    // The operand with its branch target where that instruction landed; any other operand as it is.
    CilOperand Remap(CilOperand operand, IReadOnlyDictionary<int, int> offsets);
}
