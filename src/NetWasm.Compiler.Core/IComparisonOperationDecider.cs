// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core;

// Decides a comparison or two-operand branch on two constants of one kind, one strategy a kind.
public interface IComparisonOperationDecider<in T>
{
    // Whether the comparison holds, or the branch is taken, for these operands; null when the operation is neither.
    bool? Decide(CilOperation operation, T left, T right);
}
