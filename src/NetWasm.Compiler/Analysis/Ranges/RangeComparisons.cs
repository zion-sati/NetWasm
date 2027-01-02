// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Ranges;

internal static class RangeComparisons
{
    // A test's relation is an equality or a signed comparison, or the opposite of one; never unsigned.
    public static RangeComparison Opposite(RangeComparison relation) => relation switch
    {
        RangeComparison.Equal => RangeComparison.NotEqual,
        RangeComparison.NotEqual => RangeComparison.Equal,
        RangeComparison.Less => RangeComparison.GreaterOrEqual,
        RangeComparison.GreaterOrEqual => RangeComparison.Less,
        RangeComparison.LessOrEqual => RangeComparison.Greater,
        _ => RangeComparison.LessOrEqual,
    };

    // What a branch's operands satisfy on its taken or fall-through edge, or null for an instruction that does not
    // branch on a comparison.
    public static RangeComparison? Of(CilOperation operation, bool taken) => operation switch
    {
        CilOperation.BranchIfTrue => taken ? RangeComparison.NotEqual : RangeComparison.Equal,
        CilOperation.BranchIfFalse => taken ? RangeComparison.Equal : RangeComparison.NotEqual,
        CilOperation.BranchIfEqual => taken ? RangeComparison.Equal : RangeComparison.NotEqual,
        CilOperation.BranchIfNotEqual => taken ? RangeComparison.NotEqual : RangeComparison.Equal,
        CilOperation.BranchIfLessThanSigned => taken ? RangeComparison.Less : RangeComparison.GreaterOrEqual,
        CilOperation.BranchIfLessThanOrEqualSigned => taken ? RangeComparison.LessOrEqual : RangeComparison.Greater,
        CilOperation.BranchIfGreaterThanSigned => taken ? RangeComparison.Greater : RangeComparison.LessOrEqual,
        CilOperation.BranchIfGreaterThanOrEqualSigned => taken ? RangeComparison.GreaterOrEqual : RangeComparison.Less,
        CilOperation.BranchIfLessThanUnsigned => taken ? RangeComparison.LessUnsigned : RangeComparison.GreaterOrEqualUnsigned,
        CilOperation.BranchIfLessThanOrEqualUnsigned => taken ? RangeComparison.LessOrEqualUnsigned : RangeComparison.GreaterUnsigned,
        CilOperation.BranchIfGreaterThanUnsigned => taken ? RangeComparison.GreaterUnsigned : RangeComparison.LessOrEqualUnsigned,
        CilOperation.BranchIfGreaterThanOrEqualUnsigned => taken ? RangeComparison.GreaterOrEqualUnsigned : RangeComparison.LessUnsigned,
        _ => null,
    };
}
