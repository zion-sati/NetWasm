// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Loops.InvariantExpressions;

internal interface IInvariantExpressionReader
{
    // The longest run from first and before limit that is an expression with a branch; null where none is.
    InvariantExpression? Read(InvariantExpressionScope scope, int first, int limit);
}
