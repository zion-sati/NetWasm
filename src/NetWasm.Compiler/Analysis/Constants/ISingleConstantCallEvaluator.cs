// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// What a call of the method with one float argument returns when the argument is this constant: the operand of the
// ldc.i4 or ldc.r4 that pushes it, or null where the compiler does not know it.
internal interface ISingleConstantCallEvaluator
{
    CilOperand? Evaluate(MethodInstanceModel method, float argument);
}
