// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// Moves between locals, arguments and the stack, constants, branches and leaves, comparisons, and integer arithmetic
// without overflow checks or division. A field, element or static access (which can run a type initializer), a call, an
// allocation and a conversion can throw.
internal sealed class NonThrowingInstructionClassifier : INonThrowingInstructionClassifier
{
    public bool Classify(CilOperation operation) => operation is
        CilOperation.Nop or CilOperation.LoadArgument or CilOperation.StoreArgument or CilOperation.LoadLocal or
        CilOperation.StoreLocal or CilOperation.LoadInt32 or CilOperation.LoadInt64 or CilOperation.LoadFloat32 or
        CilOperation.LoadFloat64 or CilOperation.LoadVector128 or CilOperation.LoadNull or CilOperation.Duplicate or CilOperation.Pop or
        CilOperation.Add or CilOperation.Subtract or CilOperation.Multiply or CilOperation.BitwiseAnd or
        CilOperation.BitwiseOr or CilOperation.BitwiseXor or CilOperation.ShiftLeft or CilOperation.ShiftRightSigned or
        CilOperation.ShiftRightUnsigned or CilOperation.Negate or CilOperation.OnesComplement or
        CilOperation.CompareEqual or CilOperation.CompareGreaterThanSigned or CilOperation.CompareGreaterThanUnsigned or
        CilOperation.CompareLessThanSigned or CilOperation.CompareLessThanUnsigned or CilOperation.Branch or
        CilOperation.BranchIfTrue or CilOperation.BranchIfFalse or CilOperation.BranchIfEqual or
        CilOperation.BranchIfNotEqual or CilOperation.BranchIfGreaterThanSigned or
        CilOperation.BranchIfGreaterThanUnsigned or CilOperation.BranchIfGreaterThanOrEqualSigned or
        CilOperation.BranchIfGreaterThanOrEqualUnsigned or CilOperation.BranchIfLessThanSigned or
        CilOperation.BranchIfLessThanUnsigned or CilOperation.BranchIfLessThanOrEqualSigned or
        CilOperation.BranchIfLessThanOrEqualUnsigned or CilOperation.Leave;
}
