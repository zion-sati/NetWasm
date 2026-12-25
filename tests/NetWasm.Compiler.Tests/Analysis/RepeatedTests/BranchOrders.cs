// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.RepeatedTests;

// The conditional branches, and what each does with two values: brtrue and brfalse compare their one with zero, the right one
// here.
internal static class BranchOrders
{
    internal static readonly CilOperation[] All =
    [
        CilOperation.BranchIfTrue, CilOperation.BranchIfFalse, CilOperation.BranchIfEqual, CilOperation.BranchIfNotEqual,
        CilOperation.BranchIfLessThanSigned, CilOperation.BranchIfLessThanUnsigned,
        CilOperation.BranchIfLessThanOrEqualSigned, CilOperation.BranchIfLessThanOrEqualUnsigned,
        CilOperation.BranchIfGreaterThanSigned, CilOperation.BranchIfGreaterThanUnsigned,
        CilOperation.BranchIfGreaterThanOrEqualSigned, CilOperation.BranchIfGreaterThanOrEqualUnsigned,
    ];

    internal static bool Takes(CilOperation branch, int left, int right) => branch switch
    {
        CilOperation.BranchIfTrue or CilOperation.BranchIfNotEqual => left != right,
        CilOperation.BranchIfFalse or CilOperation.BranchIfEqual => left == right,
        CilOperation.BranchIfLessThanSigned => left < right,
        CilOperation.BranchIfLessThanUnsigned => (uint)left < (uint)right,
        CilOperation.BranchIfLessThanOrEqualSigned => left <= right,
        CilOperation.BranchIfLessThanOrEqualUnsigned => (uint)left <= (uint)right,
        CilOperation.BranchIfGreaterThanSigned => left > right,
        CilOperation.BranchIfGreaterThanUnsigned => (uint)left > (uint)right,
        CilOperation.BranchIfGreaterThanOrEqualSigned => left >= right,
        CilOperation.BranchIfGreaterThanOrEqualUnsigned => (uint)left >= (uint)right,
        _ => throw new ArgumentOutOfRangeException(nameof(branch)),
    };
}
