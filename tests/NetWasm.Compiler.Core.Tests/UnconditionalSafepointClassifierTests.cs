// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core.Tests;

public sealed class UnconditionalSafepointClassifierTests
{
    private readonly UnconditionalSafepointClassifier _classifier = new();

    [Theory]
    [InlineData(CilOperation.NewObject)]
    [InlineData(CilOperation.NewArray)]
    [InlineData(CilOperation.NewRectangularArray)]
    [InlineData(CilOperation.NewBoundedRectangularArray)]
    [InlineData(CilOperation.Box)]
    [InlineData(CilOperation.CallIndirect)]
    [InlineData(CilOperation.MaterializeType)]
    [InlineData(CilOperation.GetObjectType)]
    public void AnAllocationRequiresARootDecision(CilOperation operation) => Assert.True(Requires(operation, new CilOperand.None()));

    [Theory]
    [InlineData(CilOperation.Call)]
    [InlineData(CilOperation.CompareExchange)]
    [InlineData(CilOperation.LoadStaticDataElement)]
    [InlineData(CilOperation.StoreRectangularArrayElement)]
    [InlineData(CilOperation.Add)]
    public void AnotherInstructionDoesNot(CilOperation operation) => Assert.False(Requires(operation, new CilOperand.None()));

    private bool Requires(CilOperation operation, CilOperand operand) =>
        _classifier.RequiresRootDecision(new(0, 1, operation, operand));
}
