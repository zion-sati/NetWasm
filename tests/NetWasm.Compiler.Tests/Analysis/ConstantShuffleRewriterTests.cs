// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

using static ConstantVectorTestSupport;

// The rewriter over fakes of its three actors: what it asks of each and how it splices the answers into the body.
public sealed class ConstantShuffleRewriterTests
{
    private readonly Sites _sites = new();
    private readonly Indices _indices = new();
    private readonly Lanes _lanes = new();

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void ConstructorRejectsMissingDependency(int missing) =>
        Assert.Throws<ArgumentNullException>(() => new ConstantShuffleRewriter(
            missing == 0 ? null! : _sites,
            missing == 1 ? null! : _indices,
            missing == 2 ? null! : _lanes));

    [Fact]
    public void RewriteRejectsAMissingBody() => Assert.Throws<ArgumentNullException>(() => Rewriter().Rewrite(null!));

    // The proofs name instructions by offset, which the rewrite renumbers: a body holding one is left alone, unread.
    [Theory]
    [InlineData("array bounds")]
    [InlineData("integer checks")]
    [InlineData("array stores")]
    public void ABodyWithAProofIsLeftAlone(string proof)
    {
        var body = Body([Op(CilOperation.LoadVector128, new CilOperand.VectorBytes(1, 2)), Op(CilOperation.Nop)]);
        body = proof switch
        {
            "array bounds" => body with { ArrayBoundsProof = new(body.Instructions, [], [], []) },
            "integer checks" => body with { IntegerCheckProof = new(body.Instructions, [], []) },
            _ => body with { ArrayStoreProof = new(body.Instructions, []) },
        };
        _sites.Found = [new(2, 4)];

        Assert.Same(body, Rewriter().Rewrite(body));
        Assert.Equal(0, _sites.Asked);
    }

    [Fact]
    public void ABodyWithNoShuffleIsLeftAloneAndNoIndicesAreLookedFor()
    {
        var body = Body([Op(CilOperation.Nop)]);

        Assert.Same(body, Rewriter().Rewrite(body));
        Assert.Equal(0, _indices.Asked);
    }

    [Fact]
    public void ShufflesWithNoConstantIndicesLeaveTheBodyAlone()
    {
        var body = Body([Op(CilOperation.LoadVector128, new CilOperand.VectorBytes(1, 2)), Op(CilOperation.Nop)]);
        _sites.Found = [new(2, 4)];

        Assert.Same(body, Rewriter().Rewrite(body));
        Assert.Equal(body, _indices.AskedBody);
        Assert.Equal([new ShuffleSite(2, 4)], _indices.AskedSites);
        Assert.Empty(_lanes.Composed);
    }

    // `ldarg; ldvec; shuffle; ret` becomes `ldarg; shuffle-constant; ret`, numbered from 0.
    [Fact]
    public void AShuffleOfConstantIndicesBecomesTheShuffleConstantAndItsIndicesLoadGoes()
    {
        var body = Body([Op(CilOperation.LoadVector128, new CilOperand.VectorBytes(1, 2)), Op(CilOperation.Nop)]);
        _sites.Found = [new(2, 4)];
        _indices.Answers = [new(2, 4, new(7, 8))];

        var rewritten = Rewriter().Rewrite(body);

        Assert.Equal([CilOperation.LoadArgument, CilOperation.ShuffleConstant, CilOperation.Return],
            rewritten.Instructions.Select(static instruction => instruction.Operation));
        Assert.Equal(new CilOperand.VectorBytes(7 + 4, 8), rewritten.Instructions[1].Operand);
        Assert.Equal([0, 1, 2], rewritten.Instructions.Select(static instruction => instruction.Offset));
        Assert.Equal([(new CilOperand.VectorBytes(7, 8), 4)], _lanes.Composed);
    }

    [Fact]
    public void OnlyTheShufflesWithConstantIndicesAreRewritten()
    {
        var body = Body([
            Op(CilOperation.Pop), Op(CilOperation.Nop),
            Op(CilOperation.LoadVector128, new CilOperand.VectorBytes(1, 2)), Op(CilOperation.Nop)]);
        _sites.Found = [new(2, 8), new(4, 2)];
        _indices.Answers = [new(4, 2, new(5, 6))];

        var rewritten = Rewriter().Rewrite(body);

        Assert.Equal(
            [CilOperation.LoadArgument, CilOperation.Pop, CilOperation.Nop, CilOperation.ShuffleConstant, CilOperation.Return],
            rewritten.Instructions.Select(static instruction => instruction.Operation));
        Assert.Equal([(new CilOperand.VectorBytes(5, 6), 2)], _lanes.Composed);
    }

    [Fact]
    public void EveryShuffleOfConstantIndicesIsRewritten()
    {
        var body = Body([
            Op(CilOperation.LoadVector128, new CilOperand.VectorBytes(1, 2)), Op(CilOperation.Nop),
            Op(CilOperation.LoadVector128, new CilOperand.VectorBytes(3, 4)), Op(CilOperation.Nop)]);
        _sites.Found = [new(2, 4), new(4, 1)];
        _indices.Answers = [new(2, 4, new(1, 2)), new(4, 1, new(3, 4))];

        var rewritten = Rewriter().Rewrite(body);

        Assert.Equal([CilOperation.LoadArgument, CilOperation.ShuffleConstant, CilOperation.ShuffleConstant, CilOperation.Return],
            rewritten.Instructions.Select(static instruction => instruction.Operation));
        Assert.Equal([(new CilOperand.VectorBytes(1, 2), 4), (new CilOperand.VectorBytes(3, 4), 1)], _lanes.Composed);
    }

    private ConstantShuffleRewriter Rewriter() => new(_sites, _indices, _lanes);

    private sealed class Sites : IShuffleSiteFinder
    {
        public ImmutableArray<ShuffleSite> Found { get; set; } = [];

        public int Asked { get; private set; }

        public ImmutableArray<ShuffleSite> Find(CilMethodBody body)
        {
            Asked++;
            return Found;
        }
    }

    private sealed class Indices : IConstantShuffleIndexFinder
    {
        public ImmutableArray<ConstantShuffle> Answers { get; set; } = [];

        public int Asked { get; private set; }

        public CilMethodBody? AskedBody { get; private set; }

        public ImmutableArray<ShuffleSite> AskedSites { get; private set; }

        public ImmutableArray<ConstantShuffle> Find(CilMethodBody body, ImmutableArray<ShuffleSite> sites)
        {
            Asked++;
            AskedBody = body;
            AskedSites = sites;
            return Answers;
        }
    }

    // Composes the indices' low half plus the lane size into the low half, so the answer shows what it was asked.
    private sealed class Lanes : IShuffleLaneComposer
    {
        public List<(CilOperand.VectorBytes Indices, int LaneSize)> Composed { get; } = [];

        public CilOperand.VectorBytes Compose(CilOperand.VectorBytes indices, int laneSize)
        {
            Composed.Add((indices, laneSize));
            return new(indices.Low + laneSize, indices.High);
        }
    }
}
