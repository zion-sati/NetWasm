// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

// A group's protected code is divided into parts at its nested groups' tries. A transfer between parts that is not the
// step to the next part's entry needs dynamic nesting, and it counts only for the innermost group whose try holds both
// its ends: in the groups around that one, both ends lie in the same part.
public sealed class NestedFlowClassifierTests
{
    [Fact]
    public void NoGroupsNeedNesting() => Assert.Empty(Classify(State(2, (0, 1))));

    [Fact]
    public void AGroupWithoutNestedGroupsHasOnePartAndOneFoundIsNotAskedAgain()
    {
        var group = new ExceptionGroupSource(0, 4, []);
        var transfers = new CountedTransfers(null);
        var classifier = new NestedFlowClassifier(new ProtectedPartStartReader(), new TryTreeBuilder(), transfers);
        var state = State(4, (0, 1), (1, 2), (2, 1));

        Assert.Empty(classifier.Classify(state, [new(group, [])]));
        Assert.Equal(0, transfers.Asked);
        Assert.Equal([group], classifier.Classify(state, [new(group, [new(2, 1, [])])]));
        Assert.Equal(1, transfers.Asked);
    }

    [Fact]
    public void StepsToEachNextPartsEntryKeepTheCodeOneRange()
    {
        var (outer, inner) = (new ExceptionGroupSource(0, 10, []), new ExceptionGroupSource(4, 2, []));
        var state = State(10, (0, 1), (1, 4), (4, 5), (5, 6), (6, 7));

        Assert.Empty(Classify(state, (outer, [inner]), (inner, [])));
    }

    [Fact]
    public void AReturnToAnEarlierPartNeedsNesting()
    {
        var (outer, inner) = (new ExceptionGroupSource(0, 10, []), new ExceptionGroupSource(4, 2, []));
        var state = State(10, (0, 1), (1, 4), (4, 5), (5, 6), (6, 2));

        Assert.Equal([outer], Classify(state, (outer, [inner]), (inner, [])));
    }

    [Fact]
    public void AJumpPastTheNextPartsEntryNeedsNesting()
    {
        var (outer, inner) = (new ExceptionGroupSource(0, 10, []), new ExceptionGroupSource(4, 2, []));
        var state = State(10, (0, 1), (1, 5), (4, 5), (5, 6));

        Assert.Equal([outer], Classify(state, (outer, [inner]), (inner, [])));
    }

    [Fact]
    public void AnEdgeLeavingTheTryIsNotATransferBetweenItsParts()
    {
        var (outer, inner) = (new ExceptionGroupSource(2, 8, []), new ExceptionGroupSource(4, 2, []));
        var state = State(12, (0, 2), (2, 4), (4, 5), (5, 6), (6, 11), (11, 3), (9, 0));

        Assert.Empty(Classify(state, (outer, [inner]), (inner, [])));
    }

    [Fact]
    public void ATransferInsideANestedGroupCountsForThatGroupOnly()
    {
        var outer = new ExceptionGroupSource(0, 20, []);
        var middle = new ExceptionGroupSource(4, 12, []);
        var inner = new ExceptionGroupSource(8, 2, []);
        var state = State(20, (0, 4), (4, 8), (8, 9), (9, 12), (12, 6));

        Assert.Equal([middle], Classify(state, (outer, [middle]), (middle, [inner]), (inner, [])));
    }

    // Each group's try holds the next one's, and the steps into them are each to the next part's entry. One transfer
    // returns to the first part of the innermost group's parent. Reading each group's whole try made this the square of
    // the depth. One pass asks about each edge at most once and climbs the try tree for it, a logarithm of the depth.
    [Fact]
    public void DeepNestingAsksAboutEachEdgeOnce()
    {
        const int depth = 20_000;
        const int blocks = depth * 2 + 2;
        var sources = Enumerable.Range(0, depth).Select(level => new ExceptionGroupSource(level, blocks - 2 * level, [])).ToArray();
        var groups = new CountedList<NestedFlowGroup>(
            [.. sources.Select((source, level) => new NestedFlowGroup(source, level + 1 < depth ? [sources[level + 1]] : []))]);
        var parent = sources[depth - 2];
        (int, int)[] edges =
            [.. Enumerable.Range(0, blocks - 1).Select(block => (block, block + 1)), (parent.TryOffset + 2, parent.TryOffset)];
        var transfers = new CountedTransfers(new PartTransferClassifier());

        var found = new NestedFlowClassifier(new ProtectedPartStartReader(), new TryTreeBuilder(), transfers)
            .Classify(State(blocks, edges), groups);

        Assert.Equal([parent], found);
        Assert.InRange(transfers.Asked, 1, edges.Length);
        // A few reads for each group and block to build the tree, and for each edge at most two for each of its 15 levels.
        Assert.InRange(groups.Read, 1, edges.Length * 40);
    }

    private static ExceptionGroupSource[] Classify(
        ControlFlowStructuringState state,
        params (ExceptionGroupSource Source, ExceptionGroupSource[] Children)[] groups) =>
        [.. new NestedFlowClassifier(new ProtectedPartStartReader(), new TryTreeBuilder(), new PartTransferClassifier())
            .Classify(state, [.. groups.Select(group => new NestedFlowGroup(group.Source, group.Children))])
            .OrderBy(source => source.TryOffset)];

    // A graph of empty blocks, block n at offset n.
    private static ControlFlowStructuringState State(int blocks, params (int From, int To)[] edges)
    {
        var successors = Enumerable.Range(0, blocks).ToDictionary(block => block, _ => new List<int>());
        var predecessors = Enumerable.Range(0, blocks).ToDictionary(block => block, _ => new List<int>());
        foreach (var (from, to) in edges)
        {
            successors[from].Add(to);
            predecessors[to].Add(from);
        }
        var empty = Enumerable.Range(0, blocks).ToImmutableDictionary(block => block, _ => ImmutableArray<int>.Empty);
        var graph = new ControlFlowGraph(
            ControlFlowStructuringStateTestFactory.Create().Graph.MethodBody,
            [.. Enumerable.Range(0, blocks).Select(block => new BasicBlock(block, block, []))],
            successors.ToImmutableDictionary(pair => pair.Key, pair => pair.Value.ToImmutableArray()),
            predecessors.ToImmutableDictionary(pair => pair.Key, pair => pair.Value.ToImmutableArray()),
            empty,
            empty,
            [.. Enumerable.Range(0, blocks)]);
        return new ControlFlowStructuringState(new ValidatedControlFlowGraph(
            graph,
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty,
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty));
    }

    // Counts the questions; without a classifier to ask, every transfer crosses parts.
    private sealed class CountedTransfers(IPartTransferClassifier? classifier) : IPartTransferClassifier
    {
        public int Asked { get; private set; }

        public bool Crosses(int[] partStarts, int from, int to)
        {
            Asked++;
            return classifier is null || classifier.Crosses(partStarts, from, to);
        }
    }

    private sealed class CountedList<T>(IReadOnlyList<T> items) : IReadOnlyList<T>
    {
        public int Read { get; private set; }

        public int Count => items.Count;

        public T this[int index]
        {
            get
            {
                Read++;
                return items[index];
            }
        }

        public IEnumerator<T> GetEnumerator() => items.GetEnumerator();

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
