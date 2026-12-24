// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// The result of an integer operation on two constants that cannot throw and wraps on overflow, so one answer holds at
// any width: the caller truncates it to its own. Pure arithmetic, as Math is; null for any other operation, which each
// caller decides for itself (division throws, a shift's count is masked by the width).
internal static class WrappingArithmetic
{
    public static long? Evaluate(CilOperation operation, long left, long right) => operation switch
    {
        CilOperation.Add => unchecked(left + right),
        CilOperation.Subtract => unchecked(left - right),
        CilOperation.Multiply => unchecked(left * right),
        CilOperation.BitwiseAnd => left & right,
        CilOperation.BitwiseOr => left | right,
        CilOperation.BitwiseXor => left ^ right,
        _ => null,
    };
}
