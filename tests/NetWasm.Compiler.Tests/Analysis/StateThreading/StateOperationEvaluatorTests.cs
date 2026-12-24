// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.StateThreading;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.StateThreading;

public sealed class StateOperationEvaluatorTests
{
    private static readonly StateOperationEvaluator Operations = new(new IntegerComparisonOperationDecider());

    [Theory]
    [InlineData(CilOperation.Add, int.MaxValue, 1, int.MinValue)]
    [InlineData(CilOperation.Subtract, int.MinValue, 1, int.MaxValue)]
    [InlineData(CilOperation.BitwiseAnd, 6, 3, 2)]
    [InlineData(CilOperation.BitwiseOr, 6, 3, 7)]
    [InlineData(CilOperation.CompareEqual, 4, 4, 1)]
    [InlineData(CilOperation.CompareEqual, 4, 5, 0)]
    [InlineData(CilOperation.BranchIfLessThanSigned, -1, 1, 1)]
    [InlineData(CilOperation.BranchIfLessThanUnsigned, -1, 1, 0)]
    [InlineData(CilOperation.CompareGreaterThanUnsigned, -1, int.MaxValue, 1)]
    [InlineData(CilOperation.CompareGreaterThanUnsigned, -2, -1, 0)]
    [InlineData(CilOperation.BranchIfNotEqual, 0, -1, 1)]
    [InlineData(CilOperation.Multiply, 2, 3, null)]
    public void AnOperationIsWhatInt32sGive(CilOperation operation, int left, int right, int? expected) =>
        Assert.Equal(expected, Operations.Evaluate(operation, left, right));

    [Fact]
    public void ItNeedsTheComparisons() => Assert.Throws<ArgumentNullException>(() => new StateOperationEvaluator(null!));
}
