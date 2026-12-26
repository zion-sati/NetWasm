// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IConstantVectorFolder
{
    // What the call returns when its last arguments are the constants, in order, and how many of them it takes; null for a
    // call that is not folded or takes more constants than there are.
    FoldedVector? Fold(CilInstruction call, IReadOnlyList<CilOperand.VectorBytes> constants);
}
