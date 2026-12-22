// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// An element access is in bounds where its array is fresh and its index, a constant, is below the array's length.
public sealed class FreshArrayAccessCheckerTests
{
    private static readonly FreshArrayFact Array = new(null, 3);
    private readonly FreshArrayAccessChecker _checker = new();

    private static CilInstruction Instruction(CilOperation operation) => new(0, 1, operation, new CilOperand.None());

    [Theory]
    [InlineData(CilOperation.LoadArrayElement)]
    [InlineData(CilOperation.LoadArrayElementReference)]
    [InlineData(CilOperation.LoadArrayElementAddress)]
    public void ALoadTakesTheArrayAndTheIndex(CilOperation operation)
    {
        Assert.True(_checker.IsInBounds(Instruction(operation), [new(5, null), Array, new(2, null)]));
        Assert.False(_checker.IsInBounds(Instruction(operation), [new(5, null), Array, new(3, null)]));
    }

    [Theory]
    [InlineData(CilOperation.StoreArrayElement)]
    [InlineData(CilOperation.StoreArrayElementReference)]
    public void AStoreTakesTheArrayTheIndexAndTheValue(CilOperation operation)
    {
        Assert.True(_checker.IsInBounds(Instruction(operation), [Array, new(0, null), FreshArrayFact.Unknown]));
        Assert.False(_checker.IsInBounds(Instruction(operation), [Array, new(-1, null), FreshArrayFact.Unknown]));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(2, true)]
    [InlineData(3, false)]
    [InlineData(-1, false)]
    public void TheIndexIsBelowTheLengthAndNotNegative(int index, bool expected)
    {
        Assert.Equal(expected,
            _checker.IsInBounds(Instruction(CilOperation.LoadArrayElement), [Array, new(index, null)]));
    }

    [Fact]
    public void AnArrayThatIsNotFreshOrAnIndexThatIsNotAConstantIsNotInBounds()
    {
        var load = Instruction(CilOperation.LoadArrayElement);

        Assert.False(_checker.IsInBounds(load, [FreshArrayFact.Unknown, new(0, null)]));
        Assert.False(_checker.IsInBounds(load, [Array, FreshArrayFact.Unknown]));
        Assert.False(_checker.IsInBounds(load, [new(null, null), new(0, null)]));
    }

    [Fact]
    public void AnInstructionThatAccessesNoElementIsNotInBounds()
    {
        Assert.False(_checker.IsInBounds(Instruction(CilOperation.Add), [Array, new(0, null)]));
    }
}
