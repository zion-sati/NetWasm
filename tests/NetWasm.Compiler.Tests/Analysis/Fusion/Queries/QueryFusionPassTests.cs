// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Fusion.Queries;
using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Fusion.Queries;

using static QueryBodies;

// The queries of a body are its nops, each at a line of its own, and a fusion takes out those of its batch.
public sealed class QueryFusionPassTests
{
    private const long Plenty = 1L << 40;
    private readonly Parts _parts = new();

    private static CilMethodBody Code(IEnumerable<int> lines, int size = 0)
    {
        var code = new CilBuilder();
        for (var index = 0; index < size; index++) code.Op(index % 2 == 0 ? CilOperation.LoadNull : CilOperation.Pop);
        int[] queries = [.. lines];
        foreach (var _ in queries) code.Op(CilOperation.Nop);
        return Lined(code.Return(), [.. Enumerable.Repeat(0, size), .. queries, 0]);
    }

    private static int[] Lines(CilMethodBody body) =>
        [.. body.Instructions.Where(static instruction => instruction.Operation == CilOperation.Nop).Select(static instruction => instruction.LineOffset)];

    private QueryFusionProgress Fuse(CilMethodBody body, long work = Plenty, long waste = Plenty) =>
        new QueryFusionPass(_parts, _parts).Fuse(Root, new(body, work, waste));

    [Fact]
    public void QueriesAreFusedTogether()
    {
        Assert.Empty(Lines(Fuse(Code([1, 2, 3])).Body));
        Assert.Equal(["1,2,3"], _parts.Batches);
    }

    [Fact]
    public void ABodyWithoutQueriesStays()
    {
        var body = Code([]);

        Assert.Same(body, Fuse(body).Body);
        Assert.Empty(_parts.Batches);
    }

    // Those that gained are tried again without the ones that did not.
    [Fact]
    public void AQueryWhoseObjectStaysIsLeft()
    {
        _parts.Stay = [2];

        Assert.Equal([2], Lines(Fuse(Code([1, 2, 3])).Body));
        Assert.Equal(["1,2,3", "1,3"], _parts.Batches);
    }

    // The next ones wait, since one of them may stay too.
    [Fact]
    public void OnlyThoseThatGainedAreTriedAgain()
    {
        _parts.Stay = [2, 5];

        Assert.Equal([2, 5], Lines(Fuse(Code([1, 2, 3, 4, 5, 6], ManagedInliningBudget.MaximumInstructions - 1 - 3 * QueryFusionPass.InstructionsPerQuery)).Body));
        Assert.Equal(["1,2,3", "1,3", "4,5,6", "4,6"], _parts.Batches);
    }

    // Each had the room it has alone, so none is tried by itself.
    [Fact]
    public void QueriesThatAllStayAreLeftAtOnce()
    {
        _parts.Stay = [1, 2, 3, 4];

        Assert.Equal([1, 2, 3, 4], Lines(Fuse(Code([1, 2, 3, 4])).Body));
        Assert.Equal(["1,2,3,4"], _parts.Batches);
    }

    // One that takes all the room fails the others too; it is tried alone in the end, and the batches grow again.
    [Fact]
    public void WhereOneTookTheRoomHalfAsManyAreTried()
    {
        _parts.Large = 1;

        Assert.Equal([1], Lines(Fuse(Code([1, 2, 3, 4, 5, 6, 7, 8])).Body));
        Assert.Equal(["1,2,3,4,5,6,7,8", "1,2,3,4", "1,2", "1", "2", "3,4", "5,6,7,8"], _parts.Batches);
    }

    // As the call that joins two conditions, which the second operator's body makes.
    [Fact]
    public void ACallAFusionBringsIsTriedNext()
    {
        _parts.Brings = 2;

        Assert.Empty(Lines(Fuse(Code([1, 2])).Body));
        Assert.Equal(["1,2", "1,2", "1,2"], _parts.Batches);
    }

    [Fact]
    public void ACallThatAlwaysBringsAnotherEnds()
    {
        _parts.Brings = int.MaxValue;

        Fuse(Code([1]));

        Assert.Equal(QueryFusionPass.MaximumOpenings, _parts.Batches.Count);
    }

    [Theory]
    [InlineData(3, "1,2,3")]
    [InlineData(1, "1")]
    public void ABatchHasTheRoomTheMethodLeaves(int queries, string batch)
    {
        Fuse(Code([1, 2, 3, 4], ManagedInliningBudget.MaximumInstructions - 1 - queries * QueryFusionPass.InstructionsPerQuery));

        Assert.Equal(batch, _parts.Batches[0]);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-2)]
    public void AMethodWithoutRoomIsLeft(int queries)
    {
        var body = Code([1], ManagedInliningBudget.MaximumInstructions - 1 - queries * QueryFusionPass.InstructionsPerQuery);

        Assert.Same(body, Fuse(body).Body);
        Assert.Empty(_parts.Batches);
    }

    // Each batch opened costs what the body has then, and what its calls bring gives that many times over.
    [Fact]
    public void TheWorkIsBounded()
    {
        _parts.Large = 1;
        _parts.Opened = 100;

        Assert.Equal((-50, 2), (Fuse(Code([1, 2, 3, 4]), 150).Work, _parts.Batches.Count));
        _parts.Batches.Clear();
        _parts.Brought = 5;
        Assert.Equal((50, 5), (Fuse(Code([1, 2, 3, 4]), 150).Work, _parts.Batches.Count));
    }

    // Only what the attempts that gained nothing went through counts, and the queries left then stay as they are.
    [Fact]
    public void TheWasteIsBounded()
    {
        _parts.Large = 1;
        _parts.Walked = 100;

        var fused = Fuse(Code([1, 2, 3, 4]), waste: 250);

        Assert.Equal((-50, 3), (fused.Waste, _parts.Batches.Count));
        Assert.Equal([1, 2, 3, 4], Lines(fused.Body));
    }

    [Fact]
    public void WhatAFusionTookIsNoWaste()
    {
        _parts.Walked = 100;

        var fused = Fuse(Code([1, 2]), waste: 50);

        Assert.Equal(50, fused.Waste);
        Assert.Empty(Lines(fused.Body));
    }

    [Fact]
    public void WithoutAnyWasteLeftNoneIsTried()
    {
        var body = Code([1]);

        Assert.Equal((body, 0L), (Fuse(body, waste: 0).Body, Fuse(body, waste: 0).Waste));
        Assert.Empty(_parts.Batches);
    }

    // So that the halves of a batch that took longer have their turn.
    [Fact]
    public void ABatchMayWasteHalfOfWhatIsLeft()
    {
        _parts.Large = 1;
        _parts.Walked = 100;

        Fuse(Code([1, 2]), waste: 250);

        Assert.Equal([125, 75, 25], _parts.MaximumWalks);
    }

    // The next pass may open more calls with them. The work goes on from the pass before.
    [Fact]
    public void WhatOnePassLeavesTheNextTries()
    {
        _parts.Stay = [1, 2];
        var progress = Fuse(Code([1, 2, 3]));
        _parts.Stay = [];
        _parts.Batches.Clear();

        var fused = Fuse(progress.Body, progress.Work);

        Assert.Empty(Lines(fused.Body));
        Assert.Equal(["1,2"], _parts.Batches);
        Assert.Equal(progress.Work - 1, fused.Work);
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var pass = new QueryFusionPass(_parts, _parts);

        Assert.Throws<ArgumentNullException>("queries", () => new QueryFusionPass(null!, _parts));
        Assert.Throws<ArgumentNullException>("fuser", () => new QueryFusionPass(_parts, null!));
        Assert.Throws<ArgumentNullException>("method", () => pass.Fuse(null!, new(Code([]), 1, 1)));
        Assert.Throws<ArgumentNullException>("progress", () => pass.Fuse(Root, null!));
    }

    private sealed class Parts : IQueryCallReader, IBatchFuser
    {
        public List<string> Batches { get; } = [];

        // The queries whose object no fusion takes out, and one no batch it is in gains anything with.
        public int[] Stay { get; set; } = [];

        public int? Large { get; set; }

        // How many more times a fusion leaves a call at each of its lines.
        public int Brings { get; set; }

        public int Opened { get; set; } = 1;

        public int Brought { get; set; }

        public List<long> MaximumWalks { get; } = [];

        public long Walked { get; set; }

        public ImmutableArray<QueryCalls> Read(CilMethodBody body) =>
        [
            .. body.Instructions.Where(static instruction => instruction.Operation == CilOperation.Nop)
                .Select(static instruction => new QueryCalls([instruction.Offset], [instruction.LineOffset])),
        ];

        public BatchFusion Fuse(MethodInstanceModel method, CilMethodBody body, ImmutableArray<QueryCalls> batch, long maximumWalk)
        {
            MaximumWalks.Add(maximumWalk);
            int[] lines = [.. batch.Select(static query => query.Lines.Single())];
            Batches.Add(string.Join(',', lines));
            if (Large is { } large && lines.Contains(large)) return new(null, [], HadRoom: false, Opened, Brought, Walked);
            if (lines.Any(Stay.Contains)) return new(null, [.. batch.Where(query => !query.Lines.Overlaps(Stay))], HadRoom: true, Opened, Brought, Walked);
            return new(Code(Lines(body).Except(Brings-- > 0 ? [] : lines)), batch, HadRoom: true, Opened, Brought, Walked);
        }
    }
}
