// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops.Elementwise;

public sealed class ElementwiseLaneSelectorTests
{
    private static readonly CilInstruction Array = new(0, 1, CilOperation.LoadArgument, new CilOperand.Index(0));
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Int64 = CliTypeIdentity.Primitive("i8", CliValueKind.I8);

    // A stored value is of the kind the array holds.
    [Theory]
    [InlineData(CliValueKind.I4, true)]
    [InlineData(CliValueKind.I8, false)]
    public void AStoredValueIsOfTheLoopsKind(CliValueKind value, bool selected) =>
        Assert.Equal(selected ? CliValueKind.I4 : null, Select(
            new([new Store(Array, 0, Int32, new Invariant([], value))], [], [], [], [], [])));

    // A copied element is of the loop's kind, from an array the loop does not write.
    [Fact]
    public void ACopiedElementIsOfTheLoopsKindAndOfAnUnwrittenArray()
    {
        var other = Array with { Operand = new CilOperand.Index(1) };
        ElementwiseBody Copying(Element copy) =>
            new([new Store(Array, 0, Int32, new Invariant([], CliValueKind.I4))], [], [], new() { [2] = copy }, [], []);

        Assert.Equal(CliValueKind.I4, Select(Copying(new Element(other, 0, Int32))));
        Assert.Null(Select(Copying(new Element(other, 0, Int64))));
        Assert.Null(Select(Copying(new Element(Array, 0, Int32))));
    }

    // A value held in a local is computed in lanes too, or dropped when nothing reads it, so it is one they compute without
    // throwing.
    [Fact]
    public void AHeldValueIsOneTheLanesCompute()
    {
        var other = Array with { Operand = new CilOperand.Index(1) };
        ElementwiseBody Holding(ElementwiseNode value) =>
            new([new Store(Array, 0, Int32, new Invariant([], CliValueKind.I4))], [], [], [], [], new() { [2] = value });

        Assert.Equal(CliValueKind.I4, Select(Holding(new Unary(CilOperation.Negate, new Element(other, 0, Int32)))));
        Assert.Null(Select(Holding(new Element(other, 0, Int64))));
        Assert.Null(Select(Holding(new Binary(CilOperation.Divide, new Linear(0, 1), new Element(other, 0, Int32)))));
        Assert.Null(Select(Holding(new Binary(CilOperation.Divide, new Linear(0, 1), new Invariant([], CliValueKind.I4)))));
    }

    private static CliValueKind? Select(ElementwiseBody body) =>
        new ElementwiseLaneSelector(new ElementwiseLaneSupportDecider(), new ElementwiseHazardFinder())
            .Select(body, [CliValueKind.I4, CliValueKind.I4, CliValueKind.I4]);
}
