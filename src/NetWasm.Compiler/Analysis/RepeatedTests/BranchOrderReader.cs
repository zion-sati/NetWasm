// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.RepeatedTests;

internal sealed class BranchOrderReader : IBranchOrderReader
{
    public BranchOrder? Read(CilOperation branch) => branch switch
    {
        CilOperation.BranchIfTrue or CilOperation.BranchIfNotEqual => new(ValueOrder.Below | ValueOrder.Above, false),
        CilOperation.BranchIfFalse or CilOperation.BranchIfEqual => new(ValueOrder.Same, false),
        CilOperation.BranchIfLessThanSigned => new(ValueOrder.Below, false),
        CilOperation.BranchIfLessThanUnsigned => new(ValueOrder.Below, true),
        CilOperation.BranchIfLessThanOrEqualSigned => new(ValueOrder.Below | ValueOrder.Same, false),
        CilOperation.BranchIfLessThanOrEqualUnsigned => new(ValueOrder.Below | ValueOrder.Same, true),
        CilOperation.BranchIfGreaterThanSigned => new(ValueOrder.Above, false),
        CilOperation.BranchIfGreaterThanUnsigned => new(ValueOrder.Above, true),
        CilOperation.BranchIfGreaterThanOrEqualSigned => new(ValueOrder.Above | ValueOrder.Same, false),
        CilOperation.BranchIfGreaterThanOrEqualUnsigned => new(ValueOrder.Above | ValueOrder.Same, true),
        _ => null,
    };
}
