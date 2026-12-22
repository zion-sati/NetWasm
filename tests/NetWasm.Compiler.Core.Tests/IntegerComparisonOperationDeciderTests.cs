// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core.Tests;

// Each comparison and two-operand branch on a pair below, at, and above, signed and unsigned, int32 widened and int64.
public sealed class IntegerComparisonOperationDeciderTests
{
    private static readonly IntegerComparisonOperationDecider Decider = new();

    [Theory]
    [InlineData(CilOperation.CompareEqual, 3, 3, true)]
    [InlineData(CilOperation.CompareEqual, 3, 4, false)]
    [InlineData(CilOperation.BranchIfEqual, -1, -1, true)]
    [InlineData(CilOperation.BranchIfEqual, -1, 1, false)]
    [InlineData(CilOperation.BranchIfNotEqual, -1, 1, true)]
    [InlineData(CilOperation.BranchIfNotEqual, 7, 7, false)]
    [InlineData(CilOperation.CompareGreaterThanSigned, 1, -1, true)]
    [InlineData(CilOperation.BranchIfGreaterThanSigned, -1, 1, false)]
    [InlineData(CilOperation.BranchIfGreaterThanSigned, 2, 2, false)]
    [InlineData(CilOperation.CompareGreaterThanUnsigned, -1, 1, true)]
    [InlineData(CilOperation.BranchIfGreaterThanUnsigned, 1, -1, false)]
    [InlineData(CilOperation.CompareLessThanSigned, -1, 1, true)]
    [InlineData(CilOperation.BranchIfLessThanSigned, 1, -1, false)]
    [InlineData(CilOperation.CompareLessThanUnsigned, 1, -1, true)]
    [InlineData(CilOperation.BranchIfLessThanUnsigned, -1, 1, false)]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualSigned, 2, 2, true)]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualSigned, -1, 1, false)]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualUnsigned, -1, 1, true)]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualUnsigned, 1, -1, false)]
    [InlineData(CilOperation.BranchIfLessThanOrEqualSigned, 2, 2, true)]
    [InlineData(CilOperation.BranchIfLessThanOrEqualSigned, 1, -1, false)]
    [InlineData(CilOperation.BranchIfLessThanOrEqualUnsigned, 1, -1, true)]
    [InlineData(CilOperation.BranchIfLessThanOrEqualUnsigned, -1, 1, false)]
    public void DecidesEachComparisonAsItsSignednessOrders(CilOperation operation, int left, int right, bool expected) =>
        Assert.Equal(expected, Decider.Decide(operation, left, right));

    // An int32 pair arrives sign-extended: the unsigned order is uint's (int.MinValue above int.MaxValue), and an int64
    // pair keeps ulong's.
    [Fact]
    public void WidenedInt32KeepsItsUnsignedOrderAndInt64HasItsOwn()
    {
        Assert.True(Decider.Decide(CilOperation.BranchIfGreaterThanUnsigned, int.MinValue, int.MaxValue));
        Assert.Equal(unchecked((uint)int.MinValue) > (uint)int.MaxValue,
            Decider.Decide(CilOperation.CompareGreaterThanUnsigned, int.MinValue, int.MaxValue));
        Assert.True(Decider.Decide(CilOperation.BranchIfLessThanUnsigned, long.MaxValue, long.MinValue));
        Assert.True(Decider.Decide(CilOperation.BranchIfLessThanSigned, long.MinValue, long.MaxValue));
    }

    [Theory]
    [InlineData(CilOperation.Add)]
    [InlineData(CilOperation.BranchIfTrue)]
    [InlineData(CilOperation.BranchIfFalse)]
    [InlineData(CilOperation.Branch)]
    [InlineData(CilOperation.Switch)]
    public void AnythingElseIsNoComparison(CilOperation operation) => Assert.Null(Decider.Decide(operation, 1, 1));
}
