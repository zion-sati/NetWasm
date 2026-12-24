// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core.Tests;

public sealed class ExceptionalTransferClassifierTests
{
    private readonly ExceptionalTransferClassifier _classifier = new();

    [Theory]
    [InlineData(CilOperation.Call)]
    [InlineData(CilOperation.NewObject)]
    [InlineData(CilOperation.NewArray)]
    [InlineData(CilOperation.Box)]
    [InlineData(CilOperation.CallIndirect)]
    [InlineData(CilOperation.MaterializeType)]
    [InlineData(CilOperation.GetObjectType)]
    [InlineData(CilOperation.LoadRectangularArrayElement)]
    [InlineData(CilOperation.LoadRectangularArrayElementAddress)]
    [InlineData(CilOperation.StoreRectangularArrayElement)]
    [InlineData(CilOperation.CompareExchange)]
    [InlineData(CilOperation.LoadStaticDataElement)]
    [InlineData(CilOperation.Divide)]
    [InlineData(CilOperation.Throw)]
    [InlineData(CilOperation.EndFinally)]
    public void AnInstructionThatMayThrowTransfersControl(CilOperation operation) =>
        Assert.True(MayTransfer(operation, new CilOperand.None()));

    [Theory]
    [InlineData(CilOperation.Add)]
    [InlineData(CilOperation.LoadLocal)]
    [InlineData(CilOperation.Leave)]
    public void AnotherInstructionDoesNot(CilOperation operation) => Assert.False(MayTransfer(operation, new CilOperand.None()));

    [Fact]
    public void OnlyACheckedNumericConversionMayThrow()
    {
        Assert.True(MayTransfer(CilOperation.ConvertNumeric, new CilOperand.NumericConversion(32, false, true, false, false)));
        Assert.False(MayTransfer(CilOperation.ConvertNumeric, new CilOperand.NumericConversion(32, false, false, false, false)));
        Assert.False(MayTransfer(CilOperation.ConvertNumeric, new CilOperand.None()));
    }

    private bool MayTransfer(CilOperation operation, CilOperand operand) => _classifier.MayTransfer(new(0, 1, operation, operand));
}
