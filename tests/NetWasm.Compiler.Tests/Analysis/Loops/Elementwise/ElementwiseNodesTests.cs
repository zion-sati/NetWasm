// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops.Elementwise;

public sealed class ElementwiseNodesTests
{
    private static readonly CilInstruction Array = new(0, 1, CilOperation.LoadArgument, new CilOperand.Index(0));
    private static readonly Element Item = new(Array, 0, CliTypeIdentity.Primitive("i4", CliValueKind.I4));
    private static readonly Accumulator Sum = new(3);
    private static readonly Reference Walked = new(Array);

    [Fact]
    public void ANodeReadsWhatItsOperandsRead()
    {
        ElementwiseNode[] Around(ElementwiseNode node) =>
        [
            node, new Unary(CilOperation.Negate, node), new Shift(CilOperation.ShiftLeft, node, 1),
            new Binary(CilOperation.Add, node, new Linear(1, 0)), new Binary(CilOperation.Add, new Linear(1, 0), node),
        ];

        Assert.All(Around(Sum), static node => Assert.Equal([Sum], ElementwiseNodes.Accumulators(node)));
        Assert.All(Around(Item), static node => Assert.Equal([Item], ElementwiseNodes.Elements(node)));
        Assert.All(Around(Walked), static node => Assert.True(ElementwiseNodes.References(node)));
        Assert.All(Around(new Linear(1, 0)), static node =>
        {
            Assert.Empty(ElementwiseNodes.Accumulators(node));
            Assert.Empty(ElementwiseNodes.Elements(node));
            Assert.False(ElementwiseNodes.References(node));
        });
    }

    [Theory]
    [InlineData(CilOperation.Add, 2, 3, 1, 4, 3, 7)]
    [InlineData(CilOperation.Subtract, 2, 3, 1, 4, 1, -1)]
    [InlineData(CilOperation.Multiply, 0, 3, 2, 5, 6, 15)]
    [InlineData(CilOperation.Multiply, 2, 5, 0, 3, 6, 15)]
    [InlineData(CilOperation.BitwiseAnd, 0, 6, 0, 3, 0, 2)]
    [InlineData(CilOperation.BitwiseOr, 0, 6, 0, 3, 0, 7)]
    [InlineData(CilOperation.BitwiseXor, 0, 6, 0, 3, 0, 5)]
    public void LinearValuesFold(CilOperation operation, int scale, int offset, int otherScale, int otherOffset, int foldedScale,
        int foldedOffset) =>
        Assert.Equal(new Linear(foldedScale, foldedOffset),
            ElementwiseNodes.Combine(operation, new Linear(scale, offset), new Linear(otherScale, otherOffset)));

    [Fact]
    public void ALinearResultOutOfRangeOrOfNoLinearFormStaysAnOperation()
    {
        var (large, one, counter) = (new Linear(0, ElementwiseNodes.MaximumOffset - 1), new Linear(0, 1), new Linear(1, 0));
        Assert.Equal(new Binary(CilOperation.Add, large, one), ElementwiseNodes.Combine(CilOperation.Add, large, one));
        var scaled = new Linear(ElementwiseNodes.MaximumOffset - 1, 0);
        Assert.Equal(new Binary(CilOperation.Add, scaled, counter), ElementwiseNodes.Combine(CilOperation.Add, scaled, counter));
        Assert.Equal(new Binary(CilOperation.Multiply, counter, counter),
            ElementwiseNodes.Combine(CilOperation.Multiply, counter, counter));
        Assert.Equal(new Binary(CilOperation.BitwiseAnd, counter, one),
            ElementwiseNodes.Combine(CilOperation.BitwiseAnd, counter, one));
        Assert.Equal(new Binary(CilOperation.BitwiseAnd, one, counter),
            ElementwiseNodes.Combine(CilOperation.BitwiseAnd, one, counter));
        Assert.Null(ElementwiseNodes.Combine(CilOperation.Divide, counter, one));
    }

    // Two values the loop does not change make a third, except an integer quotient, which can throw.
    [Fact]
    public void InvariantValuesCombineAheadOfTheLoop()
    {
        Assert.Equal(CliValueKind.F8, Combined(CilOperation.Divide, CliValueKind.F8, CliValueKind.F8));
        Assert.Equal(CliValueKind.F4, Combined(CilOperation.Divide, CliValueKind.F4, CliValueKind.F4));
        Assert.Equal(CliValueKind.I8, Combined(CilOperation.Add, CliValueKind.I8, CliValueKind.Unknown));
        Assert.Equal(CliValueKind.I8, Combined(CilOperation.Add, CliValueKind.Unknown, CliValueKind.I8));
        Assert.Null(Combined(CilOperation.Divide, CliValueKind.I4, CliValueKind.I4));
        Assert.IsType<Binary>(ElementwiseNodes.Combine(CilOperation.Add, new Invariant([Array], CliValueKind.I4), Item));
        Assert.IsType<Binary>(ElementwiseNodes.Combine(CilOperation.Add, Item, new Invariant([Array], CliValueKind.I4)));
    }

    [Fact]
    public void AHoistedValueRunsItsCodeThenTheOperations()
    {
        var negate = new CilInstruction(0, 1, CilOperation.Negate, new CilOperand.None());

        var hoisted = ElementwiseNodes.Hoisted(new Invariant([Array], CliValueKind.I8), negate);

        Assert.Equal([Array, negate], hoisted.Code);
        Assert.Equal(CliValueKind.I8, hoisted.Kind);
    }

    [Fact]
    public void AConstantIsAnInvariantAndTheCounterIsNot()
    {
        var constant = ElementwiseNodes.AsInvariant(new Linear(0, 7));

        Assert.Equal(new CilOperand.ConstantI4(7), Assert.Single(constant!.Code).Operand);
        Assert.Equal(CliValueKind.I4, constant.Kind);
        Assert.Null(ElementwiseNodes.AsInvariant(new Linear(1, 7)));
        Assert.Null(ElementwiseNodes.AsInvariant(Item));
    }

    [Fact]
    public void DepthCountsTheOperandsHeldWhileAnotherIsPushed()
    {
        Assert.Equal(4, ElementwiseNodes.Depth(Item));
        Assert.Equal(4, ElementwiseNodes.Depth(new Unary(CilOperation.Negate, Item)));
        Assert.Equal(5, ElementwiseNodes.Depth(new Shift(CilOperation.ShiftLeft, Item, 1)));
        Assert.Equal(5, ElementwiseNodes.Depth(new Binary(CilOperation.Add, Item, Item)));
        Assert.Equal(13, ElementwiseNodes.Depth([new Store(Array, 0, Item.Type, Item)], [new Fold(3, CilOperation.Add, Item)]));
    }

    [Fact]
    public void AValuesKindIsItsOperands()
    {
        var (unknown, wide) = (new Invariant([], CliValueKind.Unknown), new Invariant([], CliValueKind.I8));
        Assert.Equal(CliValueKind.I4, ElementwiseNodes.Kind(new Linear(1, 0)));
        Assert.Equal(CliValueKind.I4, ElementwiseNodes.Kind(Item));
        Assert.Equal(CliValueKind.I8, ElementwiseNodes.Kind(new Unary(CilOperation.Negate, wide)));
        Assert.Equal(CliValueKind.I8, ElementwiseNodes.Kind(new Binary(CilOperation.Add, wide, unknown)));
        Assert.Equal(CliValueKind.I8, ElementwiseNodes.Kind(new Binary(CilOperation.Add, unknown, wide)));
        Assert.Equal(CliValueKind.I8, ElementwiseNodes.Kind(new Shift(CilOperation.ShiftLeft, wide, 1)));
    }

    private static CliValueKind? Combined(CilOperation operation, CliValueKind left, CliValueKind right) =>
        (ElementwiseNodes.Combine(operation, new Invariant([Array], left), new Invariant([Array], right)) as Invariant)?.Kind;
}
