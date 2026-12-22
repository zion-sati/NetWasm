// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.InvariantCalls;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.InvariantCalls.InvariantCallFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Loops.InvariantCalls;

public sealed class StackKindReaderTests
{
    private static CliValueKind Read(CilInstruction[] code, int index, bool isStatic = true, OperandCalledMethods? calledMethods = null) =>
        new StackKindReader(calledMethods ?? new OperandCalledMethods()).Read(State(code, isStatic: isStatic), index);

    [Theory]
    [InlineData(CilOperation.LoadFloat32, CliValueKind.F4)]
    [InlineData(CilOperation.ConvertFloat32, CliValueKind.F4)]
    [InlineData(CilOperation.LoadFloat64, CliValueKind.F8)]
    [InlineData(CilOperation.ConvertFloat64, CliValueKind.F8)]
    [InlineData(CilOperation.LoadInt32, CliValueKind.Unknown)]
    public void AnInstructionThatNamesItsKindLeavesIt(CilOperation operation, CliValueKind kind) =>
        Assert.Equal(kind, Read([I(operation)], 0));

    [Theory]
    [InlineData(0, CliValueKind.I4)]
    [InlineData(1, CliValueKind.F8)]
    [InlineData(9, CliValueKind.Unknown)]
    public void ALocalLeavesItsKind(int local, CliValueKind kind) =>
        Assert.Equal(kind, Read([Local(local)], 0));

    [Theory]
    [InlineData(true, 0, CliValueKind.F8)]
    [InlineData(true, 1, CliValueKind.F8)]
    [InlineData(true, 5, CliValueKind.Unknown)]
    [InlineData(false, 0, CliValueKind.Unknown)]
    [InlineData(false, 1, CliValueKind.F8)]
    [InlineData(false, 2, CliValueKind.F8)]
    [InlineData(false, 5, CliValueKind.Unknown)]
    public void AnArgumentLeavesItsParametersKindOfWhichAnInstanceMethodsThisIsNone(bool isStatic, int argument, CliValueKind kind) =>
        Assert.Equal(kind, Read([Arg(argument)], 0, isStatic));

    [Fact]
    public void ACallLeavesItsReturnKind() =>
        Assert.Equal(CliValueKind.F4, Read([Call(SqrtF)], 0));

    [Fact]
    public void ACallOfNoKnownMethodLeavesNoKnownKind() =>
        Assert.Equal(CliValueKind.Unknown, Read([I(CilOperation.Call)], 0));

    [Fact]
    public void ArithmeticLeavesItsLastOperandsKindAndEachInstructionOfTheChainKeepsIt()
    {
        var state = State([F4(1), Arg(0), I(CilOperation.Add), I(CilOperation.Negate)]);

        Assert.Equal(CliValueKind.F8, new StackKindReader(new OperandCalledMethods()).Read(state, 3));
        Assert.Equal([null, CliValueKind.F8, CliValueKind.F8, CliValueKind.F8], state.Kinds);
    }

    [Fact]
    public void AKindReadBeforeIsNotReadAgain()
    {
        var calledMethods = new OperandCalledMethods();
        var state = State([Call(SqrtF)]);
        var reader = new StackKindReader(calledMethods);

        Assert.Equal(CliValueKind.F4, reader.Read(state, 0));
        Assert.Equal(CliValueKind.F4, reader.Read(state, 0));
        Assert.Equal(1, calledMethods.Asked);
    }

    [Fact]
    public void RejectsAMissingResolver() =>
        Assert.Throws<ArgumentNullException>(() => new StackKindReader(null!));
}
