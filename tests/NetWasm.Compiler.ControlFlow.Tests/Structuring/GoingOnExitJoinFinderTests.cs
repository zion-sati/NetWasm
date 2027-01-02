// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structuring;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.Structuring.ExceptionGroups.ExceptionGroupFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

public sealed class GoingOnExitJoinFinderTests
{
    private readonly Joins _joins = new();

    [Fact]
    public void EveryPartAndInputIsNeeded()
    {
        Assert.Throws<ArgumentNullException>("selfContained", () => new GoingOnExitJoinFinder(null!, _joins));
        Assert.Throws<ArgumentNullException>("joins", () => new GoingOnExitJoinFinder(new SelfContainedWayFinder(), null!));
        var finder = new GoingOnExitJoinFinder(new SelfContainedWayFinder(), _joins);
        var graph = State().Graph;
        Assert.Throws<ArgumentNullException>("graph", () => { finder.Find(null!, [], [], []); });
        Assert.Throws<ArgumentNullException>("exits", () => { finder.Find(graph, null!, [], []); });
        Assert.Throws<ArgumentNullException>("loop", () => { finder.Find(graph, [], null!, []); });
        Assert.Throws<ArgumentNullException>("allowed", () => { finder.Find(graph, [], [], null!); });
    }

    // 1 and 2 are a loop. 3 and 6 end; 4 goes on to 5, which ends where it leads to.
    [Theory]
    [InlineData("345", "45", 8)]
    [InlineData("45", "45", 8)]
    [InlineData("34", "", 4)]
    [InlineData("36", "", null)]
    public void AnExitThatEndsByItselfIsLeftOut(string exits, string asked, int? join)
    {
        var graph = State([(1, 2), (2, 1), (4, 5), (5, 7), (7, 8)]).Graph;

        var found = new GoingOnExitJoinFinder(new Ended(), _joins)
            .Find(graph, [.. exits.Select(static exit => exit - '0')], [1, 2], [3, 4, 5, 6, 7, 8]);

        Assert.Equal(join, found);
        Assert.Equal(asked, string.Concat(_joins.Exits));
    }

    // It asks about the code outside the loop, in the allowed blocks.
    [Fact]
    public void TheLoopAndWhatIsNotAllowedAreNoCodeOfAnExit()
    {
        var ended = new Ended();

        new GoingOnExitJoinFinder(ended, _joins).Find(State().Graph, [3, 4], [1, 2], [1, 3, 4, 5]);

        Assert.Equal("345", ended.Code);
    }

    private sealed class Ended : ISelfContainedWayFinder
    {
        public string? Code { get; private set; }

        public ImmutableHashSet<int> Find(ControlFlowGraph graph, IReadOnlyCollection<int> entries, Func<int, bool> isCode)
        {
            Code = string.Concat(Enumerable.Range(0, 10).Where(isCode));
            return [.. entries.Where(static entry => entry is 3 or 6)];
        }
    }

    private sealed class Joins : ITerminatingExitJoinFinder
    {
        public IReadOnlyCollection<int> Exits { get; private set; } = [];

        public int? Find(ControlFlowGraph graph, IReadOnlyCollection<int> exits, ImmutableHashSet<int> loop,
            ImmutableHashSet<int> allowed)
        {
            Exits = exits;
            return 8;
        }
    }
}
