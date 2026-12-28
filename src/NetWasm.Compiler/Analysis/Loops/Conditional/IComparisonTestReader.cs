// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

internal interface IComparisonTestReader
{
    // What holds where the comparison or two-operand branch does or, negated, where it does not; null for any other operation.
    ComparisonTest? Read(CilOperation operation, bool negated);
}
