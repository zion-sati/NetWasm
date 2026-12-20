// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// IEEE 754 decides a comparison of two floating values: an ordered comparison is false when either value is NaN and
// the unordered forms (bne.un, blt.un, cgt.un and the others) are true then, and -0.0 equals +0.0.
internal sealed class FloatingComparisonOperationDecider : IComparisonOperationDecider<double>
{
    public bool? Decide(CilOperation operation, double left, double right) => operation switch
    {
        CilOperation.CompareEqual or CilOperation.BranchIfEqual => left == right,
        CilOperation.BranchIfNotEqual => !(left == right),
        CilOperation.CompareGreaterThanSigned or CilOperation.BranchIfGreaterThanSigned => left > right,
        CilOperation.CompareGreaterThanUnsigned or CilOperation.BranchIfGreaterThanUnsigned => !(left <= right),
        CilOperation.CompareLessThanSigned or CilOperation.BranchIfLessThanSigned => left < right,
        CilOperation.CompareLessThanUnsigned or CilOperation.BranchIfLessThanUnsigned => !(left >= right),
        CilOperation.BranchIfGreaterThanOrEqualSigned => left >= right,
        CilOperation.BranchIfGreaterThanOrEqualUnsigned => !(left < right),
        CilOperation.BranchIfLessThanOrEqualSigned => left <= right,
        CilOperation.BranchIfLessThanOrEqualUnsigned => !(left > right),
        _ => null,
    };
}
