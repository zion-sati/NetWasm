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
        var transfers = new CountedTransfers();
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

    [Fact]
    public void DeepNestingReadsEachEdgeOnce()
    {
        // Each group's try holds the next one's, and the steps into them are each to the next part's entry. One transfer
        // returns to the first part of the innermost group's parent. Reading each group's whole try made this the
        // square of the depth: four times the depth took sixteen times as long. One pass over the edges, with a climb of
        // the try tree per edge, takes a little over four times as long. Each depth keeps its fastest of five runs, so a
        // shared or instrumented machine's pauses do not decide the ratio.
        _ = DeepNesting(20_000);
        var shallow = Fastest(50_000);
        var deep = Fastest(200_000);

        Assert.True(deep < shallow * 8, $"Four times the depth took {deep / shallow:F1} times as long ({shallow} then {deep}).");
    }

    private static TimeSpan Fastest(int depth) => Enumerable.Range(0, 5).Select(_ => DeepNesting(depth)).Min();

    // Classifies the nesting at the depth, checks the answer and gives the time it took.
    private static TimeSpan DeepNesting(int depth)
    {
        var blocks = depth * 2 + 2;
        var groups = new (ExceptionGroupSource Source, ExceptionGroupSource[] Children)[depth];
        var sources = Enumerable.Range(0, depth).Select(level => new ExceptionGroupSource(level, blocks - 2 * level, [])).ToArray();
        for (var level = 0; level < depth; level++)
        {
            groups[level] = (sources[level], level + 1 < depth ? [sources[level + 1]] : []);
        }
        var innermost = sources[depth - 1];
        var edges = Enumerable.Range(0, blocks - 1).Select(block => (block, block + 1)).ToList();
        var parent = sources[depth - 2];
        edges.Add((parent.TryOffset + 2, parent.TryOffset));
        var state = State(blocks, [.. edges]);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        var started = System.Diagnostics.Stopwatch.StartNew();

        var found = Classify(state, groups);

        var elapsed = started.Elapsed;
        Assert.Equal([parent], found);
        Assert.DoesNotContain(innermost, found);
        return elapsed;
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

    private sealed class CountedTransfers : IPartTransferClassifier
    {
        public int Asked { get; private set; }

        public bool Crosses(int[] partStarts, int from, int to)
        {
            Asked++;
            return true;
        }
    }
}
