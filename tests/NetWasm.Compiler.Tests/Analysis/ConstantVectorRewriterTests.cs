// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

using static ConstantVectorTestSupport;

// A Create of constants becomes one LoadVector128 of its bytes, lowest lane first, each lane little-endian: integers
// truncated to the lane as Create converts them, floats by their bits.
public sealed class ConstantVectorRewriterTests
{
    [Theory]
    [InlineData("i4", new long[] { 1, -1, 0x01020304, int.MinValue }, false,
        "01 00 00 00 ff ff ff ff 04 03 02 01 00 00 00 80")]
    // A byte lane keeps the low byte of its int32 literal.
    [InlineData("u1", new long[] { 0x1ff, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, -1 }, false,
        "ff 01 02 03 04 05 06 07 08 09 0a 0b 0c 0d 0e ff")]
    [InlineData("i2", new long[] { -2, 3, 0x7fff, -32768, 0x12345, 0, 1, 2 }, false,
        "fe ff 03 00 ff 7f 00 80 45 23 00 00 01 00 02 00")]
    [InlineData("i8", new long[] { -1, 0x0102030405060708 }, false, "ff ff ff ff ff ff ff ff 08 07 06 05 04 03 02 01")]
    // conv.i8 sign-extends an int32 literal.
    [InlineData("i8", new long[] { -1, 2 }, true, "ff ff ff ff ff ff ff ff 02 00 00 00 00 00 00 00")]
    // One constant for every lane.
    [InlineData("i4", new long[] { 7 }, false, "07 00 00 00 07 00 00 00 07 00 00 00 07 00 00 00")]
    public void IntegerConstantsBecomeTheirBytes(string element, long[] values, bool widened, string expected)
    {
        var lane = Lane(element);
        var body = Body([.. Literals(values, lane.StackKind, widened), Call(Create(lane, values.Length))]);

        var rewritten = new ConstantVectorRewriter(new IntrinsicCallReader(new Calls(), new Intrinsics()), new NonFallthroughEntryFinder()).Rewrite(body);

        Assert.Equal([CilOperation.LoadArgument, CilOperation.LoadVector128, CilOperation.Return],
            rewritten.Instructions.Select(static instruction => instruction.Operation));
        Assert.Equal(expected, Bytes(Assert.IsType<CilOperand.VectorBytes>(rewritten.Instructions[1].Operand)));
    }

    // conv.u8 zero-extends an int32 literal.
    [Fact]
    public void AnUnsignedWideningZeroExtends()
    {
        var lane = Lane("u8");
        var body = Body([
            Op(CilOperation.LoadInt32, new CilOperand.ConstantI4(-1)), Op(CilOperation.ConvertInt64Unsigned),
            Op(CilOperation.LoadInt64, new CilOperand.ConstantI8(1)),
            Call(Create(lane, 2)),
        ]);

        var rewritten = new ConstantVectorRewriter(new IntrinsicCallReader(new Calls(), new Intrinsics()), new NonFallthroughEntryFinder()).Rewrite(body);

        Assert.Equal("ff ff ff ff 00 00 00 00 01 00 00 00 00 00 00 00",
            Bytes(Assert.IsType<CilOperand.VectorBytes>(rewritten.Instructions[1].Operand)));
    }

    [Fact]
    public void FloatingConstantsBecomeTheirBits()
    {
        var singles = Body([
            Op(CilOperation.LoadFloat32, new CilOperand.ConstantF4(1.5f)),
            Op(CilOperation.LoadFloat32, new CilOperand.ConstantF4(-0f)),
            Op(CilOperation.LoadFloat32, new CilOperand.ConstantF4(float.NaN)),
            Op(CilOperation.LoadFloat32, new CilOperand.ConstantF4(float.NegativeInfinity)),
            Call(Create(Lane("f4"), 4)),
        ]);
        var doubles = Body([
            Op(CilOperation.LoadFloat64, new CilOperand.ConstantF8(2.5)),
            Call(Create(Lane("f8"), 1)),
        ]);
        var rewriter = new ConstantVectorRewriter(new IntrinsicCallReader(new Calls(), new Intrinsics()), new NonFallthroughEntryFinder());

        Assert.Equal("00 00 c0 3f 00 00 00 80 00 00 c0 ff 00 00 80 ff",
            Bytes(Assert.IsType<CilOperand.VectorBytes>(rewriter.Rewrite(singles).Instructions[1].Operand)));
        Assert.Equal("00 00 00 00 00 00 04 40 00 00 00 00 00 00 04 40",
            Bytes(Assert.IsType<CilOperand.VectorBytes>(rewriter.Rewrite(doubles).Instructions[1].Operand)));
    }

    public enum Unmatched
    {
        VariableElement,
        BranchIntoTheConstants,
        BranchToTheCreate,
        TooFewConstants,
        NativeLanes,
        IntegerForAFloat,
        WideLiteralForANarrowLane,
        NotACreate,
        NoVector,
        Proof,
    }

    [Theory]
    [InlineData(Unmatched.VariableElement)]
    [InlineData(Unmatched.BranchIntoTheConstants)]
    [InlineData(Unmatched.BranchToTheCreate)]
    [InlineData(Unmatched.TooFewConstants)]
    [InlineData(Unmatched.NativeLanes)]
    [InlineData(Unmatched.IntegerForAFloat)]
    [InlineData(Unmatched.WideLiteralForANarrowLane)]
    [InlineData(Unmatched.NotACreate)]
    [InlineData(Unmatched.NoVector)]
    [InlineData(Unmatched.Proof)]
    public void OtherCreatesStay(Unmatched shape)
    {
        var lane = shape switch
        {
            Unmatched.NativeLanes => Lane("nativeint"),
            Unmatched.IntegerForAFloat => Lane("f4"),
            _ => Lane("i4"),
        };
        CilInstruction[] constants = shape switch
        {
            Unmatched.VariableElement => [.. Literals([1, 0, 3], CliValueKind.I4, false), Argument()],
            Unmatched.TooFewConstants => [Argument(), .. Literals([1, 0, 3], CliValueKind.I4, false)],
            Unmatched.WideLiteralForANarrowLane =>
                [.. Literals([1, 0, 3], CliValueKind.I4, false), Op(CilOperation.LoadInt64, new CilOperand.ConstantI8(2))],
            _ => Literals([1, 0, 3, 2], CliValueKind.I4, false),
        };
        CilInstruction[] instructions = shape switch
        {
            Unmatched.BranchIntoTheConstants => [Op(CilOperation.Branch, new CilOperand.BranchTarget(3)), .. constants],
            Unmatched.BranchToTheCreate => [Op(CilOperation.Branch, new CilOperand.BranchTarget(6)), .. constants],
            _ => constants,
        };
        var create = shape switch
        {
            Unmatched.NotACreate => Shuffle(lane),
            Unmatched.NoVector => ToScalar(lane),
            _ => Create(lane, 4),
        };
        var body = Body([.. instructions, Call(create)]);
        if (shape == Unmatched.Proof)
        {
            body = body with { ArrayBoundsProof = new(body.Instructions, [], [], []) };
        }

        Assert.Same(body, new ConstantVectorRewriter(new IntrinsicCallReader(new Calls(), new Intrinsics()), new NonFallthroughEntryFinder()).Rewrite(body));
    }

    // The walk back over the constants stops at the body's start (a body no validator would pass, as the Create has
    // too few arguments), plain or widened.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TooFewConstantsAtTheStartStay(bool widened)
    {
        var lane = Lane(widened ? "i8" : "i4");
        CilInstruction[] instructions = widened
            ? [Op(CilOperation.ConvertInt64), Call(Create(lane, 2))]
            : [.. Literals([1, 0, 3], CliValueKind.I4, false), Call(Create(lane, 4))];
        var body = new CilMethodBody(Body([]).Method, 8, [],
            [.. instructions.Select((instruction, index) => instruction with { Offset = index, NextOffset = index + 1 })]);

        Assert.Same(body, new ConstantVectorRewriter(new IntrinsicCallReader(new Calls(), new Intrinsics()), new NonFallthroughEntryFinder()).Rewrite(body));
    }

    [Fact]
    public void RejectsMissingCapabilities()
    {
        Assert.Throws<ArgumentNullException>(() => new ConstantVectorRewriter(null!, new NonFallthroughEntryFinder()));
        Assert.Throws<ArgumentNullException>(() => new ConstantVectorRewriter(new IntrinsicCallReader(new Calls(), new Intrinsics()), null!));
        Assert.Throws<ArgumentNullException>(() => new ConstantVectorRewriter(new IntrinsicCallReader(new Calls(), new Intrinsics()), new NonFallthroughEntryFinder()).Rewrite(null!));
    }
}
