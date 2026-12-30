// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Analysis.Fusion.Paths;
using NetWasm.Compiler.Analysis.Fusion.Queries;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Fusion.Queries;

using static QueryBodies;

public sealed class FusionAttemptsFactoryTests
{
    private static readonly CilMethodBody Body = Lined(new CilBuilder().Return(), 0);

    // Three queries of ten instructions each: with twenty in use, each could still have had ten.
    [Theory]
    [InlineData(20, true)]
    [InlineData(21, false)]
    public void AQueryHadRoomWhereTheOthersLeftItAsMuchAsItHasAlone(int most, bool room)
    {
        ImmutableArray<ImmutableHashSet<int>> owners = [[4], [5], [6]];
        var inliner = new Inliner { BroughtIn = [3, most, 7] };

        var attempts = new FusionAttemptsFactory(
            (given, passed) => given == owners ? new Three(passed) : throw new InvalidOperationException(), inliner, 10).Create(owners);

        Assert.True(attempts.HadRoom);
        Assert.Equal([Body, Body, Body], attempts.Attempt(Root, Body));
        Assert.Equal(room, attempts.HadRoom);
        Assert.Equal([(30, 8), (30, 8), (30, 8)], inliner.Limits);
    }

    // What one batch used says nothing of the next.
    [Fact]
    public void EachBatchHasItsOwnRecord()
    {
        var factory = new FusionAttemptsFactory(static (_, passed) => new Three(passed), new Inliner { BroughtIn = [50, 0, 0, 0, 0, 0] }, 10);

        var (first, second) = (factory.Create([[1], [2]]), factory.Create([[1], [2]]));

        Assert.Equal((3, 3), (first.Attempt(Root, Body).Count(), second.Attempt(Root, Body).Count()));
        Assert.Equal((false, true), (first.HadRoom, second.HadRoom));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var inliner = new Inliner();

        Assert.Throws<ArgumentNullException>("compose", () => new FusionAttemptsFactory(null!, inliner, 1));
        Assert.Throws<ArgumentNullException>("passed", () => new FusionAttemptsFactory(static (_, passed) => new Three(passed), null!, 1));
        Assert.Throws<ArgumentNullException>("objects", () => new RecordedObjectInliner(null!));
        Assert.Throws<ArgumentNullException>("attempts", () => new QueryAttempts(null!, new RecordedObjectInliner(inliner), 1));
        Assert.Throws<ArgumentNullException>("used", () => new QueryAttempts(new Three(inliner), null!, 1));
    }

    private sealed class Three(IPassedObjectInliner passed) : IFusionAttempts
    {
        public IEnumerable<CilMethodBody> Attempt(MethodInstanceModel method, CilMethodBody body)
        {
            for (var index = 0; index < 3; index++) yield return passed.Inline(method, body, 30, 8).Body!;
        }
    }

    private sealed class Inliner : IPassedObjectInliner
    {
        public int[] BroughtIn { get; set; } = [];

        public List<(int Instructions, int Depth)> Limits { get; } = [];

        public PassedObjectInlining Inline(MethodInstanceModel method, CilMethodBody body, int maximumInstructions, int maximumDepth)
        {
            Limits.Add((maximumInstructions, maximumDepth));
            return new(body, BroughtIn[Limits.Count - 1], 1);
        }
    }
}
