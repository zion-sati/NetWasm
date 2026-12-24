// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core;

// Decides a comparison of two integers of one width (both int32 or both int64), as ECMA-335 defines the signed and
// unsigned forms. An int32 pair arrives sign-extended, which keeps its unsigned order: the negative values stay above
// the others, each group in its own order.
public sealed class IntegerComparisonOperationDecider : IComparisonOperationDecider<long>
{
    public bool? Decide(CilOperation operation, long left, long right) => operation switch
    {
        CilOperation.CompareEqual or CilOperation.BranchIfEqual => left == right,
        CilOperation.BranchIfNotEqual => left != right,
        CilOperation.CompareGreaterThanSigned or CilOperation.BranchIfGreaterThanSigned => left > right,
        CilOperation.CompareGreaterThanUnsigned or CilOperation.BranchIfGreaterThanUnsigned => (ulong)left > (ulong)right,
        CilOperation.CompareLessThanSigned or CilOperation.BranchIfLessThanSigned => left < right,
        CilOperation.CompareLessThanUnsigned or CilOperation.BranchIfLessThanUnsigned => (ulong)left < (ulong)right,
        CilOperation.BranchIfGreaterThanOrEqualSigned => left >= right,
        CilOperation.BranchIfGreaterThanOrEqualUnsigned => (ulong)left >= (ulong)right,
        CilOperation.BranchIfLessThanOrEqualSigned => left <= right,
        CilOperation.BranchIfLessThanOrEqualUnsigned => (ulong)left <= (ulong)right,
        _ => null,
    };
}
