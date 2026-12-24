// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

// The innermost try around two offsets, as a scan over every try finds it. Block n of a graph is at offset n.
public sealed class TryTreeBuilderTests
{
    [Fact]
    public void TriesSideBySideAndNestedAnswerForTheirOwnCode()
    {
        // 0 holds 1 and 3; 1 holds 2. Offset 12 is outside.
        (int Start, int Length)[] tries = [(1, 10), (2, 4), (3, 1), (7, 2)];
        var tree = Build(13, tries);

        Assert.Equal([-1, 0, 1, 2, 1, 1, 0, 3, 3, 0, 0, -1, -1], Enumerable.Range(0, 13).Select(block => tree.InnermostHolding(block, block)));
        Assert.Equal(1, tree.InnermostHolding(3, 5));
        Assert.Equal(0, tree.InnermostHolding(3, 8));
        Assert.Equal(0, tree.InnermostHolding(8, 3));
        Assert.Equal(-1, tree.InnermostHolding(3, 12));
        Assert.Equal(-1, tree.InnermostHolding(12, 3));
    }

    [Fact]
    public void AnswersAsAScanOverTheTriesDoes()
    {
        var random = new Random(20261223);
        for (var round = 0; round < 100; round++)
        {
            var tries = new List<(int Start, int Length)>();
            Nest(0, 40, random.Next(1, 6));
            var order = tries.OrderBy(_ => random.Next()).ToArray();
            var tree = Build(41, order);

            for (var from = 0; from <= 40; from++)
            {
                for (var to = 0; to <= 40; to++)
                {
                    var holding = Enumerable.Range(0, order.Length)
                        .Where(index => Holds(order[index], from) && Holds(order[index], to))
                        .OrderBy(index => order[index].Length)
                        .ToArray();
                    Assert.Equal(holding.Length == 0 ? -1 : holding[0], tree.InnermostHolding(from, to));
                }
            }

            // A try in [start, end), sometimes the whole of it but never the same one twice, with more inside and after it.
            void Nest(int start, int end, int depth)
            {
                if (depth == 0 || end - start < 4) return;
                var middle = random.Next(start + 1, end);
                tries.Add((start, middle - start));
                Nest(start, middle - 1, depth - 1);
                Nest(middle, end, depth - 1);
            }
        }
    }

    private static bool Holds((int Start, int Length) range, int offset) => offset >= range.Start && offset < range.Start + range.Length;

    private static TryTree Build(int blocks, (int Start, int Length)[] tries)
    {
        var edges = Enumerable.Range(0, blocks).ToImmutableDictionary(block => block, _ => ImmutableArray<int>.Empty);
        ImmutableArray<BasicBlock> ordered = [.. Enumerable.Range(0, blocks).Select(block => new BasicBlock(block, block, []))];
        var graph = new ControlFlowGraph(
            ControlFlowStructuringStateTestFactory.Create().Graph.MethodBody, ordered, edges, edges, edges, edges, [.. Enumerable.Range(0, blocks)]);

        return new TryTreeBuilder().Build(
            [.. tries.Select(range => new NestedFlowGroup(new ExceptionGroupSource(range.Start, range.Length, []), []))], graph);
    }
}
