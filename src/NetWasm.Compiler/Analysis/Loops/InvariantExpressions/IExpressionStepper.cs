// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Loops.InvariantExpressions;

internal interface IExpressionStepper
{
    // Applies the instruction at index to the run read from first; false for one an expression cannot contain.
    bool Apply(InvariantExpressionScope scope, int first, int index, ExpressionWalk walk);
}
