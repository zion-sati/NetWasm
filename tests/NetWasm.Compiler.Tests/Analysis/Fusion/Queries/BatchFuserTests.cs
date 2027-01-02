// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Fusion.Queries;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion.Queries;

using static QueryBodies;

public sealed class BatchFuserTests
{
    private static readonly QueryCalls First = new([0], [40]);
    private static readonly QueryCalls Second = new([1], [50]);
    private static readonly CilMethodBody Body = Lined(new CilBuilder().Load(0).Op(CilOperation.Pop).Return(), 40, 50, 60);
    private readonly Parts _parts = new();

    private BatchFusion Fuse(params QueryCalls[] batch) => new BatchFuser(_parts, _parts, _parts, _parts, _parts).Fuse(Root, Body, [.. batch], 90);

    [Fact]
    public void TheFirstAttemptEveryQueryHasGainedWithIsTaken()
    {
        _parts.Gained = [[true, false], [true, true], [true, true]];

        var fusion = Fuse(First, Second);

        Assert.Same(_parts.Attempts[1], fusion.Fused);
        Assert.Equal([First, Second], fusion.Gained);
        Assert.Equal((5, 2, 70), (fusion.Opened, fusion.Brought, fusion.Walked));
        Assert.Equal([0, 1], _parts.Calls);
        Assert.Equal(2, _parts.Asked);
        Assert.Equal([[7], [8]], _parts.Owners);
    }

    // Those the last attempt left as they were are told from the ones that gained.
    [Fact]
    public void WithoutSuchAnAttemptTheQueriesThatGainedAreNamed()
    {
        _parts.Gained = [[false, false], [false, true]];

        var fusion = Fuse(First, Second);

        Assert.Null(fusion.Fused);
        Assert.Equal([Second], fusion.Gained);
        Assert.Equal((5, 2, 70), (fusion.Opened, fusion.Brought, fusion.Walked));
    }

    [Fact]
    public void ABodyWithoutAttemptsGainsNothing()
    {
        Assert.Empty(Fuse(First, Second).Gained);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WhetherTheyHadRoomIsAsTheAttemptsSay(bool room)
    {
        (_parts.HadRoom, _parts.Gained) = (room, [[true, false]]);

        Assert.Equal(room, Fuse(First, Second).HadRoom);
        _parts.Again([[true, true]]);
        Assert.Equal(room, Fuse(First, Second).HadRoom);
    }

    [Fact]
    public void CallsThatStayClosedAreNotTried()
    {
        _parts.Opens = false;
        _parts.Gained = [[true]];

        Assert.Equivalent(new BatchFusion(null, [], HadRoom: false, 3, 0, 0), Fuse(First));
        Assert.Equal(0, _parts.Asked);
    }

    // The others are named, to be tried without those that cannot gain, and nothing counts as work.
    [Fact]
    public void QueriesThatCannotGainAreNotTried()
    {
        _parts.Promises = [false, true];
        _parts.Gained = [[true, true]];

        Assert.Equivalent(new BatchFusion(null, [Second], HadRoom: true, 3, 0, 0), Fuse(First, Second));
        Assert.Equal(0, _parts.Asked);
    }

    [Fact]
    public void OfAQueryAloneEveryLineIsItsOwn()
    {
        _parts.Gained = [[true]];

        Assert.NotNull(Fuse(First).Fused);
        Assert.Equal([[40, 50, 60]], _parts.Owners.Select(static lines => lines.Order().ToArray()));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>("opener", () => new BatchFuser(null!, _parts, _parts, _parts, _parts));
        Assert.Throws<ArgumentNullException>("owners", () => new BatchFuser(_parts, null!, _parts, _parts, _parts));
        Assert.Throws<ArgumentNullException>("promises", () => new BatchFuser(_parts, _parts, null!, _parts, _parts));
        Assert.Throws<ArgumentNullException>("attempts", () => new BatchFuser(_parts, _parts, _parts, null!, _parts));
        Assert.Throws<ArgumentNullException>("gains", () => new BatchFuser(_parts, _parts, _parts, _parts, null!));
        Assert.Throws<ArgumentNullException>("method", () => new BatchFuser(_parts, _parts, _parts, _parts, _parts).Fuse(null!, Body, [], 1));
        Assert.Throws<ArgumentNullException>("body", () => new BatchFuser(_parts, _parts, _parts, _parts, _parts).Fuse(Root, null!, [], 1));
    }

    private sealed class Parts : ICallOpener, IQueryOwnerFinder, IQueryPromiseReader, IFusionAttemptsFactory, IQueryAttempts, IQueryGainReader
    {
        private readonly CilMethodBody _opened = Lined(new CilBuilder().Load(0).Load(0).Op(CilOperation.Pop).Op(CilOperation.Pop).Return(), 0);

        public CilMethodBody[] Attempts { get; } = [.. Enumerable.Range(0, 3).Select(static _ => Lined(new CilBuilder().Return(), 0))];

        public bool Opens { get; set; } = true;

        // Which queries may gain; every one when not said.
        public bool[]? Promises { get; set; }

        // Which queries gained with each attempt.
        public bool[][] Gained { get; set; } = [];

        public bool HadRoom { get; set; } = true;

        public long Walked => 70;

        public int Asked { get; private set; }

        public void Again(bool[][] gained) => (Gained, Asked) = (gained, 0);

        public IEnumerable<int> Calls { get; private set; } = [];

        public ImmutableArray<ImmutableHashSet<int>> Owners { get; private set; }

        public CilMethodBody? Open(MethodInstanceModel method, CilMethodBody body, ImmutableHashSet<int> calls)
        {
            Calls = calls.Order();
            return Opens ? _opened : null;
        }

        public ImmutableArray<ImmutableHashSet<int>> Find(CilMethodBody body, ImmutableArray<QueryCalls> queries) => [[7], [8]];

        public ImmutableArray<bool> Read(CilMethodBody body, CilMethodBody opened, ImmutableArray<ImmutableHashSet<int>> owners)
        {
            Assert.Equal((Body, _opened), (body, opened));
            if (Promises is not null) Assert.Equal([[7], [8]], owners);
            return Promises is null ? [.. owners.Select(static _ => true)] : [.. Promises];
        }

        public IQueryAttempts Create(ImmutableArray<ImmutableHashSet<int>> owners, long maximumWalk)
        {
            Assert.Equal(90, maximumWalk);
            Owners = owners;
            return this;
        }

        public IEnumerable<CilMethodBody> Attempt(MethodInstanceModel method, CilMethodBody body)
        {
            Assert.Same(_opened, body);
            return Attempts.Take(Gained.Length);
        }

        public ImmutableArray<bool> Read(CilMethodBody body, CilMethodBody opened, CilMethodBody fused, ImmutableArray<ImmutableHashSet<int>> owners)
        {
            Assert.Equal((Body, _opened, Attempts[Asked], Owners), (body, opened, fused, owners));
            return [.. Gained[Asked++]];
        }
    }
}
