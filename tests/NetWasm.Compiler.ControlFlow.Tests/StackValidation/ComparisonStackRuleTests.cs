// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.StackValidation;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.StackValidation.StackRuns;

namespace NetWasm.Compiler.ControlFlow.Tests.StackValidation;

// Comparisons and conditional branches.
public sealed class ComparisonStackRuleTests
{
    [Theory]
    [InlineData(CilOperation.CompareEqual, "ManagedReference ManagedReference", "I4")]
    [InlineData(CilOperation.CompareGreaterThanUnsigned, "ManagedReference ManagedReference", "I4")]
    [InlineData(CilOperation.CompareGreaterThanSigned, "ManagedReference ManagedReference", "invalid: comparison operands are incompatible: ManagedReference and ManagedReference")]
    [InlineData(CilOperation.CompareGreaterThanSigned, "F4 I4 I4", "F4 I4")]
    [InlineData(CilOperation.CompareLessThanSigned, "ManagedReference ManagedReference", "invalid: comparison operands are incompatible: ManagedReference and ManagedReference")]
    [InlineData(CilOperation.CompareLessThanSigned, "F4 I4 I4", "F4 I4")]
    [InlineData(CilOperation.CompareLessThanUnsigned, "ManagedReference ManagedReference", "invalid: comparison operands are incompatible: ManagedReference and ManagedReference")]
    [InlineData(CilOperation.CompareLessThanUnsigned, "F4 I4 I4", "F4 I4")]
    [InlineData(CilOperation.BranchIfEqual, "ManagedReference ManagedReference", "")]
    [InlineData(CilOperation.BranchIfNotEqual, "ManagedReference ManagedReference", "")]
    [InlineData(CilOperation.BranchIfGreaterThanSigned, "ManagedReference ManagedReference", "invalid: comparison operands are incompatible: ManagedReference and ManagedReference")]
    [InlineData(CilOperation.BranchIfGreaterThanSigned, "I8 I8", "")]
    [InlineData(CilOperation.BranchIfGreaterThanUnsigned, "ManagedReference ManagedReference", "invalid: comparison operands are incompatible: ManagedReference and ManagedReference")]
    [InlineData(CilOperation.BranchIfGreaterThanUnsigned, "I8 I8", "")]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualSigned, "ManagedReference ManagedReference", "invalid: comparison operands are incompatible: ManagedReference and ManagedReference")]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualSigned, "I8 I8", "")]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualUnsigned, "ManagedReference ManagedReference", "invalid: comparison operands are incompatible: ManagedReference and ManagedReference")]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualUnsigned, "I8 I8", "")]
    [InlineData(CilOperation.BranchIfLessThanSigned, "ManagedReference ManagedReference", "invalid: comparison operands are incompatible: ManagedReference and ManagedReference")]
    [InlineData(CilOperation.BranchIfLessThanSigned, "I8 I8", "")]
    [InlineData(CilOperation.BranchIfLessThanUnsigned, "ManagedReference ManagedReference", "invalid: comparison operands are incompatible: ManagedReference and ManagedReference")]
    [InlineData(CilOperation.BranchIfLessThanUnsigned, "I8 I8", "")]
    [InlineData(CilOperation.BranchIfLessThanOrEqualSigned, "ManagedReference ManagedReference", "invalid: comparison operands are incompatible: ManagedReference and ManagedReference")]
    [InlineData(CilOperation.BranchIfLessThanOrEqualSigned, "I8 I8", "")]
    [InlineData(CilOperation.BranchIfLessThanOrEqualUnsigned, "ManagedReference ManagedReference", "invalid: comparison operands are incompatible: ManagedReference and ManagedReference")]
    [InlineData(CilOperation.BranchIfLessThanOrEqualUnsigned, "I8 I8", "")]
    [InlineData(CilOperation.CompareEqual, "ManagedAddress ManagedAddress", "I4")]
    [InlineData(CilOperation.CompareEqual, "ManagedAddress NativeInt", "I4")]
    [InlineData(CilOperation.CompareEqual, "NativeInt ManagedAddress", "I4")]
    [InlineData(CilOperation.CompareEqual, "ManagedAddress I4", "invalid: comparison operands are incompatible: ManagedAddress and I4")]
    [InlineData(CilOperation.CompareEqual, "I4 ManagedAddress", "invalid: comparison operands are incompatible: I4 and ManagedAddress")]
    [InlineData(CilOperation.CompareEqual, "ManagedReference I4", "invalid: comparison operands are incompatible: ManagedReference and I4")]
    [InlineData(CilOperation.CompareEqual, "I4 I8", "invalid: comparison operands are incompatible: I4 and I8")]
    [InlineData(CilOperation.CompareEqual, "I8 I4 NativeInt", "I8 I4; 1 I4 to NativeInt")]
    [InlineData(CilOperation.BranchIfEqual, "I8 NativeInt I4", "I8; 2 I4 to NativeInt")]
    [InlineData(CilOperation.CompareEqual, "F4 F8", "I4; 0 F4 to F8")]
    [InlineData(CilOperation.BranchIfTrue, "I4", "")]
    [InlineData(CilOperation.BranchIfTrue, "I8", "")]
    [InlineData(CilOperation.BranchIfFalse, "NativeInt", "")]
    [InlineData(CilOperation.BranchIfFalse, "ManagedReference", "")]
    [InlineData(CilOperation.BranchIfTrue, "ManagedAddress", "")]
    [InlineData(CilOperation.BranchIfTrue, "F4", "invalid: branch condition is not an integer or reference")]
    public void ComparesOnlyWhatItsTableAllows(CilOperation operation, string entry, string left) =>
        Assert.Equal(left, Run(new ComparisonStackRule(), operation, entry));
}
