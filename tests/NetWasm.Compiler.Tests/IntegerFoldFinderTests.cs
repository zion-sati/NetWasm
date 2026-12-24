// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// s = s + e folds into accumulators of its own in an unrolled loop, unless the
// method takes s's address anywhere: a ref, span or pointer to s would see the
// split accumulators.
public sealed class IntegerFoldFinderTests
{
    private static readonly ImmutableArray<CliValueKind> Locals = [CliValueKind.I4, CliValueKind.I4, CliValueKind.NativeInt];

    private static readonly ImmutableArray<CilInstruction> Body =
    [
        Instruction(CilOperation.LoadLocal, 0),
        Instruction(CilOperation.LoadLocal, 1),
        new(0, 1, CilOperation.Add, new CilOperand.None()),
        Instruction(CilOperation.StoreLocal, 0),
    ];

    [Fact]
    public void AnAccumulatorTheMethodNeverAddressesFolds()
    {
        var fold = Assert.Single(new IntegerFoldFinder(new AddressTakenVariableFinder()).Find(Body, Body, Locals, static _ => true));
        Assert.Equal(0, fold.Accumulator);
        Assert.Equal(CilOperation.Add, fold.Operation);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnAccumulatorWhoseAddressTheMethodTakesDoesNotFold(bool beforeTheLoop)
    {
        CilInstruction[] address = [Instruction(CilOperation.LoadLocalAddress, 0), Instruction(CilOperation.StoreLocal, 2)];
        ImmutableArray<CilInstruction> method = beforeTheLoop ? [.. address, .. Body] : [.. Body, .. address];

        Assert.Empty(new IntegerFoldFinder(new AddressTakenVariableFinder()).Find(Body, method, Locals, static _ => true));
    }

    // s = s op e folds for an integer local the loop owns when e pushes one value without reaching beneath it to s.
    [Theory]
    [InlineData("a deeper expression", true)]
    [InlineData("a duplicated value dropped", true)]
    [InlineData("a local the loop does not own", false)]
    [InlineData("an address-sized local", false)]
    [InlineData("a local outside the locals", false)]
    [InlineData("an accumulator read twice", false)]
    [InlineData("an accumulator that is not stored", false)]
    [InlineData("an operation that does not reassociate", false)]
    [InlineData("a call in the expression", false)]
    [InlineData("an expression that takes the accumulator", false)]
    public void AStatementFoldsWhenItsExpressionStandsAlone(string shape, bool folds)
    {
        var accumulator = shape switch { "an address-sized local" => 2, "a local outside the locals" => 3, _ => 0 };
        CilInstruction[] expression = shape switch
        {
            "a deeper expression" => [Instruction(CilOperation.LoadLocal, 1), Instruction(CilOperation.LoadLocal, 1), Simple(CilOperation.Multiply)],
            "a duplicated value dropped" => [Instruction(CilOperation.LoadLocal, 1), Simple(CilOperation.Duplicate), Simple(CilOperation.Pop)],
            "an accumulator read twice" => [Instruction(CilOperation.LoadLocal, 0)],
            "a call in the expression" => [Simple(CilOperation.Call)],
            "an expression that takes the accumulator" => [Simple(CilOperation.Negate), Instruction(CilOperation.LoadLocal, 1)],
            _ => [Instruction(CilOperation.LoadLocal, 1)],
        };
        ImmutableArray<CilInstruction> body =
        [
            Instruction(CilOperation.LoadLocal, accumulator), .. expression,
            Simple(shape == "an operation that does not reassociate" ? CilOperation.Subtract : CilOperation.BitwiseXor),
            Instruction(CilOperation.StoreLocal, shape == "an accumulator that is not stored" ? 1 : accumulator),
        ];

        var found = new IntegerFoldFinder(new AddressTakenVariableFinder()).Find(body, body, Locals, _ => shape != "a local the loop does not own");

        Assert.Equal(folds ? [new IntegerFold(0, CilOperation.BitwiseXor, CliValueKind.I4)] : [], found);
    }

    [Theory]
    [InlineData(CilOperation.Add, CliValueKind.I4, 0)]
    [InlineData(CilOperation.BitwiseAnd, CliValueKind.I4, -1)]
    [InlineData(CilOperation.BitwiseOr, CliValueKind.I8, 0)]
    [InlineData(CilOperation.BitwiseAnd, CliValueKind.I8, -1)]
    public void AnAccumulatorStartsAtItsOperationsIdentity(CilOperation operation, CliValueKind kind, int value)
    {
        var identity = new IntegerFold(0, operation, kind).Identity();

        Assert.Equal(kind == CliValueKind.I8 ? new CilOperand.ConstantI8(value) : new CilOperand.ConstantI4(value), identity.Operand);
    }

    private static CilInstruction Simple(CilOperation operation) => new(0, 1, operation, new CilOperand.None());

    private static CilInstruction Instruction(CilOperation operation, int index) =>
        new(0, 1, operation, new CilOperand.Index(index));
}
