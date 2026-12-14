// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

using static ConstantVectorTestSupport;

// A Shuffle or ShuffleNative whose indices are a constant vector, which the vector rule makes of a Create of constants,
// becomes one ShuffleConstant holding the byte lanes: each lane's index times its size plus the byte's place in the
// lane, or 16 (zero) for an index past the last lane read as an unsigned number of the lane's width. The cases run both
// rules in the pipeline's order.
public sealed class ConstantShuffleRewriterTests
{
    [Theory]
    // Create(1, 0, 3, 2) of int lanes swaps each pair of lanes.
    [InlineData("i4", new long[] { 1, 0, 3, 2 }, false, "4 5 6 7 0 1 2 3 12 13 14 15 8 9 10 11")]
    // An index of 4 or -1 is past the last of four lanes.
    [InlineData("i4", new long[] { 4, -1, 0, 3 }, false, "16 16 16 16 16 16 16 16 0 1 2 3 12 13 14 15")]
    [InlineData("u2", new long[] { 7, 6, 5, 4, 3, 2, 1, 0 }, false, "14 15 12 13 10 11 8 9 6 7 4 5 2 3 0 1")]
    // A byte index is read as a byte: 0x110 is 16, past the last lane.
    [InlineData("u1", new long[] { 15, 14, 13, 12, 11, 10, 9, 8, 7, 6, 5, 4, 3, 2, 1, 0x110 },
        false, "15 14 13 12 11 10 9 8 7 6 5 4 3 2 1 16")]
    // Long lanes from int literals widened, and from long literals.
    [InlineData("i8", new long[] { 1, 0 }, true, "8 9 10 11 12 13 14 15 0 1 2 3 4 5 6 7")]
    [InlineData("i8", new long[] { 2, 0 }, false, "16 16 16 16 16 16 16 16 0 1 2 3 4 5 6 7")]
    // One constant for every lane.
    [InlineData("i4", new long[] { 2 }, false, "8 9 10 11 8 9 10 11 8 9 10 11 8 9 10 11")]
    public void ConstantIndicesBecomeByteLanes(string element, long[] indices, bool widened, string expected)
    {
        var lane = Lane(element);
        var body = Body([.. Literals(indices, lane.StackKind, widened), Call(Create(lane, indices.Length)), Call(Shuffle(lane))]);

        var rewritten = Rules().Rewrite(body);

        Assert.Equal([CilOperation.LoadArgument, CilOperation.ShuffleConstant, CilOperation.Return],
            rewritten.Instructions.Select(static instruction => instruction.Operation));
        Assert.Equal(expected, Lanes(Assert.IsType<CilOperand.VectorBytes>(rewritten.Instructions[1].Operand)));
        Assert.Equal([0, 1, 2], rewritten.Instructions.Select(static instruction => instruction.Offset));
    }

    // A branch to the first constant lands on the shuffle, which takes the vector the branch brings.
    [Fact]
    public void ABranchToTheFirstConstantLandsOnTheShuffle()
    {
        var lane = Lane("i4");
        var body = Body([
            Op(CilOperation.Branch, new CilOperand.BranchTarget(2)),
            .. Literals([1, 0, 3, 2], CliValueKind.I4, widened: false),
            Call(Create(lane, 4)),
            Call(Shuffle(lane)),
        ]);

        var rewritten = Rules().Rewrite(body);

        Assert.Equal(CilOperation.ShuffleConstant, rewritten.Instructions[2].Operation);
        Assert.Equal(new CilOperand.BranchTarget(2), rewritten.Instructions[1].Operand);
    }

    // An inlined helper's indices parameter: the constant is stored to a local, which the shuffle loads. The load goes;
    // the store stays for any other reader.
    [Fact]
    public void IndicesThroughALocalBecomeByteLanes()
    {
        var lane = Lane("i4");
        var body = Body([
            .. Literals([1, 0, 3, 2], CliValueKind.I4, widened: false),
            Call(Create(lane, 4)),
            Op(CilOperation.StoreLocal, new CilOperand.Index(0)),
            Op(CilOperation.Nop),
            Op(CilOperation.LoadLocal, new CilOperand.Index(0)),
            Call(Shuffle(lane)),
        ]);

        var rewritten = Rules().Rewrite(body);

        Assert.Equal(
            [
                CilOperation.LoadArgument, CilOperation.LoadVector128, CilOperation.StoreLocal, CilOperation.Nop,
                CilOperation.ShuffleConstant, CilOperation.Return,
            ],
            rewritten.Instructions.Select(static instruction => instruction.Operation));
        Assert.Equal("4 5 6 7 0 1 2 3 12 13 14 15 8 9 10 11",
            Lanes(Assert.IsType<CilOperand.VectorBytes>(rewritten.Instructions[4].Operand)));
    }

    // An inlined Exchange(v, Create(...), Create(...)) stores its arguments last first: the second constant and its store
    // sit between the indices' constant and their store, which the entry stacks see past.
    [Fact]
    public void IndicesStoredPastAnotherArgumentBecomeByteLanes()
    {
        var lane = Lane("i4");
        var body = Body([
            .. Literals([1, 0, 3, 2], CliValueKind.I4, widened: false),
            Call(Create(lane, 4)),
            .. Literals([0, -1, 0, -1], CliValueKind.I4, widened: false),
            Call(Create(lane, 4)),
            Op(CilOperation.StoreLocal, new CilOperand.Index(1)),
            Op(CilOperation.StoreLocal, new CilOperand.Index(0)),
            Op(CilOperation.LoadLocal, new CilOperand.Index(0)),
            Call(Shuffle(lane)),
        ], locals: 2);

        var rewritten = Rules().Rewrite(body);

        Assert.Equal(CilOperation.ShuffleConstant, rewritten.Instructions[^2].Operation);
        Assert.Equal(CilOperation.StoreLocal, rewritten.Instructions[^3].Operation);
        Assert.Equal("4 5 6 7 0 1 2 3 12 13 14 15 8 9 10 11",
            Lanes(Assert.IsType<CilOperand.VectorBytes>(rewritten.Instructions[^2].Operand)));
    }

    public enum UnmatchedLocal
    {
        AddressTaken,
        BranchBetween,
        LaterStore,
        StoredFromElsewhere,
    }

    [Theory]
    [InlineData(UnmatchedLocal.AddressTaken)]
    [InlineData(UnmatchedLocal.BranchBetween)]
    [InlineData(UnmatchedLocal.LaterStore)]
    [InlineData(UnmatchedLocal.StoredFromElsewhere)]
    public void OtherLocalIndicesKeepTheirCall(UnmatchedLocal shape)
    {
        var lane = Lane("i4");
        CilInstruction[] producer = shape == UnmatchedLocal.StoredFromElsewhere
            ? [Argument()]
            : [.. Literals([1, 0, 3, 2], CliValueKind.I4, widened: false), Call(Create(lane, 4))];
        var between = shape == UnmatchedLocal.AddressTaken
            // ldloca 0 then pop: a callee given the address could write the local.
            ? Op(CilOperation.LoadLocalAddress, new CilOperand.Index(0))
            : Argument();
        var after = shape == UnmatchedLocal.LaterStore
            ? Op(CilOperation.StoreLocal, new CilOperand.Index(0))
            : Op(CilOperation.Pop);
        var body = Body([
            .. producer,
            Op(CilOperation.StoreLocal, new CilOperand.Index(0)),
            between,
            after,
            Op(CilOperation.LoadLocal, new CilOperand.Index(0)),
            Call(Shuffle(lane)),
            .. shape == UnmatchedLocal.BranchBetween
                ? [Op(CilOperation.Branch, new CilOperand.BranchTarget(producer.Length + 4))]
                : Array.Empty<CilInstruction>(),
        ]);

        AssertKeepsTheCall(Rules().Rewrite(body));
    }

    public enum Unmatched
    {
        VariableIndex,
        BranchIntoTheConstants,
        TooFewConstants,
        NativeIndices,
        NotAShuffle,
        BranchToTheShuffle,
        Proof,
    }

    [Theory]
    [InlineData(Unmatched.VariableIndex)]
    [InlineData(Unmatched.BranchIntoTheConstants)]
    [InlineData(Unmatched.TooFewConstants)]
    [InlineData(Unmatched.NativeIndices)]
    [InlineData(Unmatched.NotAShuffle)]
    [InlineData(Unmatched.BranchToTheShuffle)]
    [InlineData(Unmatched.Proof)]
    public void OtherShufflesKeepTheirCall(Unmatched shape)
    {
        var lane = shape == Unmatched.NativeIndices ? Lane("nativeint") : Lane("i4");
        CilInstruction[] constants = shape switch
        {
            Unmatched.VariableIndex => [.. Literals([1, 0, 3], CliValueKind.I4, false), Argument()],
            Unmatched.TooFewConstants => [Argument(), Argument(), .. Literals([1, 0], CliValueKind.I4, false)],
            _ => Literals([1, 0, 3, 2], CliValueKind.I4, false),
        };
        CilInstruction[] instructions = shape switch
        {
            Unmatched.BranchIntoTheConstants => [Op(CilOperation.Branch, new CilOperand.BranchTarget(3)), .. constants],
            Unmatched.BranchToTheShuffle => [Op(CilOperation.Branch, new CilOperand.BranchTarget(7)), .. constants],
            _ => constants,
        };
        var shuffle = shape == Unmatched.NotAShuffle ? Shuffle(lane, token: 0x06000099) : Shuffle(lane);
        var body = Body([.. instructions, Call(Create(lane, 4)), Call(shuffle)]);
        if (shape == Unmatched.Proof)
        {
            body = body with { IntegerCheckProof = new(body.Instructions, [], []) };
        }

        var rewritten = Rules().Rewrite(body);

        AssertKeepsTheCall(rewritten);
        if (shape is Unmatched.Proof or Unmatched.VariableIndex or Unmatched.NativeIndices or Unmatched.TooFewConstants)
        {
            Assert.Same(body, rewritten);
        }
    }

    [Fact]
    public void RejectsMissingCapabilities()
    {
        var graphs = new ControlFlowGraphBuilderFactory().Create();
        Assert.Throws<ArgumentNullException>(() => new ConstantShuffleRewriter(null!, new Intrinsics(), graphs, Validator()));
        Assert.Throws<ArgumentNullException>(() => new ConstantShuffleRewriter(new Calls(), null!, graphs, Validator()));
        Assert.Throws<ArgumentNullException>(() => new ConstantShuffleRewriter(new Calls(), new Intrinsics(), null!, Validator()));
        Assert.Throws<ArgumentNullException>(() => new ConstantShuffleRewriter(new Calls(), new Intrinsics(), graphs, null!));
        Assert.Throws<ArgumentNullException>(() => Shuffles().Rewrite(null!));
    }

    private static void AssertKeepsTheCall(CilMethodBody rewritten)
    {
        Assert.DoesNotContain(rewritten.Instructions, static instruction => instruction.Operation == CilOperation.ShuffleConstant);
        Assert.Contains(rewritten.Instructions, static instruction =>
            instruction.Operand is CilOperand.MethodInstance { Value.Definition.Name: "Shuffle" });
    }

    private static ConstantShuffleRewriter Shuffles() =>
        new(new Calls(), new Intrinsics(), new ControlFlowGraphBuilderFactory().Create(), Validator());

    private static MethodSpecializer Rules() => new([new ConstantVectorRewriter(new Calls(), new Intrinsics()), Shuffles()]);
}
