// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.ThreeWayTests;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.ThreeWayTests;

public sealed class ThreeWayTestReaderTests
{
    private static readonly CilOperand.BranchTarget Target = new(9);
    private readonly ThreeWayTestReader _reader = new();

    [Theory]
    [InlineData(CilOperation.BranchIfTrue)]
    [InlineData(CilOperation.BranchIfFalse)]
    [InlineData(CilOperation.Select)]
    public void AOneOperandTestIsAgainstZero(CilOperation use)
    {
        var instructions = Code((CilOperation.LoadLocal, new CilOperand.Index(0)), (use, Target));

        Assert.Equal(new ThreeWayTest(1, 0, instructions[1]), _reader.Read(instructions, [0, 0], 1));
    }

    [Theory]
    [InlineData(CilOperation.BranchIfEqual)]
    [InlineData(CilOperation.BranchIfNotEqual)]
    [InlineData(CilOperation.BranchIfGreaterThanSigned)]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualSigned)]
    [InlineData(CilOperation.BranchIfLessThanSigned)]
    [InlineData(CilOperation.BranchIfLessThanOrEqualSigned)]
    [InlineData(CilOperation.BranchIfGreaterThanUnsigned)]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualUnsigned)]
    [InlineData(CilOperation.BranchIfLessThanUnsigned)]
    [InlineData(CilOperation.BranchIfLessThanOrEqualUnsigned)]
    [InlineData(CilOperation.CompareEqual)]
    [InlineData(CilOperation.CompareGreaterThanSigned)]
    [InlineData(CilOperation.CompareGreaterThanUnsigned)]
    [InlineData(CilOperation.CompareLessThanSigned)]
    [InlineData(CilOperation.CompareLessThanUnsigned)]
    public void AComparisonIsAgainstItsConstant(CilOperation use)
    {
        var instructions = Code((CilOperation.LoadLocal, new CilOperand.Index(0)), (CilOperation.LoadInt32, new CilOperand.ConstantI4(-3)), (use, Target));

        Assert.Equal(new ThreeWayTest(2, -3, instructions[2]), _reader.Read(instructions, [0, 0, 0], 1));
        // Control can enter between the constant and the comparison.
        Assert.Null(_reader.Read(instructions, [0, 0, 1], 1));
    }

    [Fact]
    public void AnythingElseIsNoTest()
    {
        var load = (CilOperation.LoadLocal, (CilOperand)new CilOperand.Index(0));
        var one = (CilOperation.LoadInt32, (CilOperand)new CilOperand.ConstantI4(1));

        Assert.Null(_reader.Read(Code(load, (CilOperation.BranchIfTrue, Target)), [0, 1], 1));
        Assert.Null(_reader.Read(Code(load, (CilOperation.Return, new CilOperand.None())), [0, 0], 1));
        Assert.Null(_reader.Read(Code(load, one, (CilOperation.Add, new CilOperand.None())), [0, 0, 0], 1));
        Assert.Throws<ArgumentNullException>(() => _reader.Read([], null!, 1));
    }

    private static ImmutableArray<CilInstruction> Code(params (CilOperation Operation, CilOperand Operand)[] code) =>
        [.. code.Select((item, at) => new CilInstruction(at, at + 1, item.Operation, item.Operand))];
}
