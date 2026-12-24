// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops.Elementwise;

public sealed class ElementwiseLaneSupportDeciderTests
{
    private static readonly CilInstruction Array = new(0, 1, CilOperation.LoadArgument, new CilOperand.Index(0));
    private readonly ElementwiseLaneSupportDecider _decider = new();

    [Theory]
    [InlineData(CliValueKind.I4, true)]
    [InlineData(CliValueKind.I8, false)]
    public void TheCounterIsAnInt32(CliValueKind kind, bool expected) =>
        Assert.Equal(expected, _decider.Decide(new Linear(1, 0), kind));

    [Fact]
    public void AnInvariantIsOfTheLoopsKindOrOfOneNotKnown()
    {
        Assert.True(_decider.Decide(new Invariant([], CliValueKind.F4), CliValueKind.F4));
        Assert.True(_decider.Decide(new Invariant([], CliValueKind.Unknown), CliValueKind.F4));
        Assert.False(_decider.Decide(new Invariant([], CliValueKind.I4), CliValueKind.F4));
    }

    [Fact]
    public void AnElementIsOfTheLoopsKind()
    {
        Assert.True(_decider.Decide(Element("i4", CliValueKind.I4), CliValueKind.I4));
        Assert.False(_decider.Decide(Element("i4", CliValueKind.I4), CliValueKind.F8));
    }

    [Theory]
    [InlineData(CilOperation.OnesComplement, CliValueKind.I8, true)]
    [InlineData(CilOperation.Negate, CliValueKind.F8, true)]
    [InlineData(CilOperation.OnesComplement, CliValueKind.F8, false)]
    public void AFloatingPointLaneIsOnlyNegated(CilOperation operation, CliValueKind kind, bool expected) =>
        Assert.Equal(expected, _decider.Decide(new Unary(operation, new Invariant([], kind)), kind));

    [Theory]
    [InlineData(CilOperation.Divide, CliValueKind.I4, false)]
    [InlineData(CilOperation.BitwiseXor, CliValueKind.I4, true)]
    [InlineData(CilOperation.Divide, CliValueKind.F4, true)]
    [InlineData(CilOperation.Add, CliValueKind.F4, true)]
    [InlineData(CilOperation.Subtract, CliValueKind.F4, true)]
    [InlineData(CilOperation.Multiply, CliValueKind.F4, true)]
    [InlineData(CilOperation.BitwiseXor, CliValueKind.F4, false)]
    public void ABinaryOperationHasALaneFormForItsKind(CilOperation operation, CliValueKind kind, bool expected) =>
        Assert.Equal(expected, _decider.Decide(new Binary(operation, new Invariant([], kind), new Invariant([], kind)), kind));

    [Theory]
    [InlineData(CliValueKind.I4, true)]
    [InlineData(CliValueKind.I8, true)]
    [InlineData(CliValueKind.F8, false)]
    public void OnlyAnIntegerLaneShifts(CliValueKind kind, bool expected) =>
        Assert.Equal(expected, _decider.Decide(new Shift(CilOperation.ShiftLeft, new Invariant([], kind), 1), kind));

    // Every operand is checked, on either side and at any depth.
    [Fact]
    public void AnOperandOfAnotherKindIsNotSupported()
    {
        var good = new Invariant([], CliValueKind.I4);
        var bad = new Invariant([], CliValueKind.F4);
        Assert.False(_decider.Decide(new Unary(CilOperation.Negate, bad), CliValueKind.I4));
        Assert.False(_decider.Decide(new Binary(CilOperation.Add, bad, good), CliValueKind.I4));
        Assert.False(_decider.Decide(new Binary(CilOperation.Add, good, bad), CliValueKind.I4));
        Assert.False(_decider.Decide(new Shift(CilOperation.ShiftLeft, bad, 1), CliValueKind.I4));
        Assert.Throws<ArgumentNullException>(() => _decider.Decide(null!, CliValueKind.I4));
    }

    private static Element Element(string name, CliValueKind kind) => new(Array, 0, CliTypeIdentity.Primitive(name, kind));
}
