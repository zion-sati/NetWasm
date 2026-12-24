// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Constants;

// What the runtime's C library function sinf, cosf or tanf returns for a float, computed while compiling, so that a
// call of a constant can become its result.
internal interface ISingleTrigonometryEvaluator
{
    // The function's value at x, bit for bit the runtime's; null for an x this does not compute (see the class).
    float? Evaluate(SingleTrigonometricFunction function, float x);
}

internal enum SingleTrigonometricFunction
{
    Sin,
    Cos,
    Tan,
}
