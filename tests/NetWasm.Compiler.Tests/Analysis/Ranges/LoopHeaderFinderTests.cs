// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Ranges;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Ranges.RangeFixture;

namespace NetWasm.Compiler.Tests.Analysis.Ranges;

public sealed class LoopHeaderFinderTests
{
    // How many edges the finder takes from the list.
    private sealed class Counted(IReadOnlyList<WalkedEdge> edges) : IReadOnlyList<WalkedEdge>
    {
        public int Read { get; private set; }

        public int Count => edges.Count;

        public WalkedEdge this[int index]
        {
            get
            {
                Read++;
                return edges[index];
            }
        }

        public IEnumerator<WalkedEdge> GetEnumerator()
        {
            for (var index = 0; index < edges.Count; index++) yield return this[index];
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    private static BlockWalk Walk(int blocks, (int From, int To)[] back, params WalkedEdge[] others) =>
        new([.. Enumerable.Range(0, blocks)], [], back.ToHashSet(), others);

    private static string Headers(BlockWalk walk) =>
        string.Join(" ", new LoopHeaderFinder().Find(walk).OrderBy(pair => pair.Key).Select(pair => $"{pair.Key}:{pair.Value}"));

    [Fact]
    public void AMethodWithoutALoopHasNoHeaders() => Assert.Equal("", Headers(Walk(2, [], new WalkedEdge(0, 1, 0))));

    [Fact]
    public void ABlockThatBranchesToItselfHoldsNoOther() => Assert.Equal("", Headers(Walk(2, [(1, 1)], new WalkedEdge(0, 1, 0))));

    // 0 leads to the loop 1..4, which holds the loop 2..3; 5 follows.
    [Fact]
    public void ABlockHasItsInnermostLoopsHeaderAndAHeaderThatOfTheLoopAroundItsOwn() =>
        Assert.Equal("2:1 3:2 4:1", Headers(Walk(6, [(3, 2), (4, 1)],
            new(0, 1, 0), new(1, 2, 1), new(2, 3, 2), new(3, 4, 3), new(4, 5, 4))));

    [Fact]
    public void TwoWaysBackToOneHeaderAreOneLoop() =>
        Assert.Equal("1:0 2:0", Headers(Walk(3, [(1, 0), (2, 0)], new WalkedEdge(0, 1, 0), new WalkedEdge(0, 2, 0))));

    // The loop 1..2 is also entered at 2, from 3, which only the loop around it leads to and which nothing else leads from.
    [Fact]
    public void ASecondWayIntoALoopIsInTheLoopAroundIt() =>
        Assert.Equal("1:0 2:1 3:0", Headers(Walk(4, [(2, 1), (2, 0)],
            new(0, 1, 0), new(1, 2, 1), new(0, 3, 0), new(3, 2, 0))));

    // Each loop holds the next and ends in a block of its own.
    [Theory]
    [InlineData(100)]
    [InlineData(1600)]
    public void EachEdgeIsReadOnceHoweverDeepTheLoopsAre(int depth)
    {
        var edges = new List<WalkedEdge>();
        for (var block = 1; block < 2 * depth; block++) edges.Add(new(block - 1, block, block - 1));
        var counted = new Counted(edges);
        BlockWalk walk = new([.. Enumerable.Range(0, 2 * depth)], [],
            Enumerable.Range(0, depth).Select(level => (2 * depth - 1 - level, level)).ToHashSet(), counted);

        var headers = new LoopHeaderFinder().Find(walk);

        Assert.Equal(edges.Count, counted.Read);
        Assert.Equal(2 * depth - 1, headers.Count);
        Assert.All(Enumerable.Range(1, depth - 1), level => Assert.Equal(level - 1, headers[level]));
        Assert.All(Enumerable.Range(0, depth), level => Assert.Equal(level, headers[2 * depth - 1 - level]));
    }

    // Two ways out of each block, to any other: loops within loops, with one way in or several.
    [Fact]
    public void AgreesWithWhatALoopIsOnAnyGraph()
    {
        var random = new Random(8);
        for (var run = 0; run < 400; run++)
        {
            var blocks = random.Next(2, 12);
            var code = new List<(CilOperation, CilOperand?)>();
            for (var block = 0; block < blocks; block++)
            {
                code.Add(Code(CilOperation.LoadArgument, 0));
                code.Add(Jump(CilOperation.BranchIfTrue, 3 * random.Next(blocks + 1)));
                code.Add(Jump(CilOperation.Branch, 3 * random.Next(blocks + 1)));
            }
            code.Add(Code(CilOperation.Return));
            var graph = Graph(Body([IntType], [], [.. code]));
            var walk = new BlockWalker().Walk(graph, [graph.Entry.Index]);

            var headers = new LoopHeaderFinder().Find(walk);

            foreach (var block in walk.Entered)
            {
                var header = walk.Entered.Reverse().Cast<int?>().FirstOrDefault(header => header != block && Holds(graph, walk, header!.Value, block));
                Assert.Equal(header, headers.TryGetValue(block, out var found) ? found : null);
            }
        }
    }

    // Whether the walk enters the block inside the header, and the block leads back to the header through such blocks alone.
    private static bool Holds(ControlFlowGraph graph, BlockWalk walk, int header, int block)
    {
        bool Inside(int other) => walk.Entered.IndexOf(other) >= walk.Entered.IndexOf(header) &&
            walk.Left.IndexOf(other) <= walk.Left.IndexOf(header);
        if (!Inside(block)) return false;
        var seen = new HashSet<int> { block };
        var pending = new Stack<int>(seen);
        while (pending.TryPop(out var next))
        {
            foreach (var successor in graph.Successors[next])
            {
                if (successor == header) return true;
                if (Inside(successor) && seen.Add(successor)) pending.Push(successor);
            }
        }
        return false;
    }

    [Fact]
    public void TheWalkIsRequired() => Assert.Throws<ArgumentNullException>(() => new LoopHeaderFinder().Find(null!));
}
