// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

public sealed class FloatingComparisonOperationDeciderTests
{
    private static readonly FloatingComparisonOperationDecider Decider = new();

    // Each comparison and two-operand branch on (1, 2), (2, 1), (1, 1), (NaN, 1) and (NaN, NaN), in that order: T where
    // it holds or is taken. Ordered forms are false on NaN, unordered (.un) forms true; NaN equals nothing, itself
    // included.
    public static TheoryData<CilOperation, string> Outcomes => new()
    {
        { CilOperation.CompareEqual, "FFTFF" },
        { CilOperation.CompareGreaterThanSigned, "FTFFF" },
        { CilOperation.CompareGreaterThanUnsigned, "FTFTT" },
        { CilOperation.CompareLessThanSigned, "TFFFF" },
        { CilOperation.CompareLessThanUnsigned, "TFFTT" },
        { CilOperation.BranchIfEqual, "FFTFF" },
        { CilOperation.BranchIfNotEqual, "TTFTT" },
        { CilOperation.BranchIfGreaterThanSigned, "FTFFF" },
        { CilOperation.BranchIfGreaterThanUnsigned, "FTFTT" },
        { CilOperation.BranchIfGreaterThanOrEqualSigned, "FTTFF" },
        { CilOperation.BranchIfGreaterThanOrEqualUnsigned, "FTTTT" },
        { CilOperation.BranchIfLessThanSigned, "TFFFF" },
        { CilOperation.BranchIfLessThanUnsigned, "TFFTT" },
        { CilOperation.BranchIfLessThanOrEqualSigned, "TFTFF" },
        { CilOperation.BranchIfLessThanOrEqualUnsigned, "TFTTT" },
    };

    [Theory]
    [MemberData(nameof(Outcomes))]
    public void EachComparisonDecidesAsIeeeDoes(CilOperation operation, string outcomes)
    {
        (double Left, double Right)[] pairs = [(1, 2), (2, 1), (1, 1), (double.NaN, 1), (double.NaN, double.NaN)];
        for (var pair = 0; pair < pairs.Length; pair++)
        {
            Assert.Equal(outcomes[pair] == 'T', Decider.Decide(operation, pairs[pair].Left, pairs[pair].Right));
        }
    }

    // -0.0 equals +0.0 as IEEE 754 compares them, though their bits differ.
    [Theory]
    [InlineData(CilOperation.CompareEqual, true)]
    [InlineData(CilOperation.BranchIfEqual, true)]
    [InlineData(CilOperation.BranchIfNotEqual, false)]
    [InlineData(CilOperation.BranchIfLessThanSigned, false)]
    public void ZeroesOfEitherSignAreEqual(CilOperation operation, bool holds) =>
        Assert.Equal(holds, Decider.Decide(operation, -0.0, 0.0));

    // An operation that is no comparison or two-operand branch decides nothing.
    [Theory]
    [InlineData(CilOperation.Add)]
    [InlineData(CilOperation.Branch)]
    [InlineData(CilOperation.BranchIfTrue)]
    [InlineData(CilOperation.CompareEqual + 1000)]
    public void OtherOperationsDecideNothing(CilOperation operation) => Assert.Null(Decider.Decide(operation, 1, 1));
}
