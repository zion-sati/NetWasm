// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.ControlFlow.Structuring.Branching;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.Structuring.Branching.BranchingGraphs;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring.Branching;

// The order a chain's bodies are built in, and what the assembler gets.
public sealed class ElseIfChainStructurerTests
{
    [Fact]
    public void BuildsEachBodyThenWhatFollowsTheLastLink()
    {
        var state = State(Chain());
        var block = state.Graph.Entry;
        ElseIfLink[] links = [new(block, 1, true, true, 2), new(block, 3, false, false, 4)];
        var builder = new Bodies();
        var assembler = new Assembler();
        HashSet<int> path = [8];

        var region = state.Calls.Run(new ElseIfChainStructurer(assembler).Structure(builder, state, 6, links, [1, 2, 3, 4], path));

        Assert.Same(assembler.Region, region);
        Assert.Equal([1, 3, 4], builder.Built.Select(call => call.Start));
        Assert.All(builder.Built, call =>
        {
            Assert.Equal(6, call.Stop);
            Assert.Equal([8], call.Path);
            Assert.NotSame(path, call.Path);
            Assert.Equal([1, 2, 3, 4], call.Allowed.Order());
        });
        Assert.Equal(6, assembler.Join);
        Assert.Same(links, assembler.Links);
        Assert.Equal(builder.Results, [.. assembler.Bodies!, assembler.Remainder!]);
    }

    private sealed class Bodies : SynchronousStructuredControlFlowBuilder
    {
        public List<(int? Start, int? Stop, ImmutableHashSet<int> Allowed, HashSet<int> Path)> Built { get; } = [];

        public List<StructuredSequenceDraft> Results { get; } = [];

        public override StructuredSequenceDraft Build(ControlFlowStructuringState state, int? start, int? stop,
            ImmutableHashSet<int> allowed, HashSet<int> path)
        {
            Built.Add((start, stop, allowed, path));
            Results.Add(new([new StructuredLabelBranchDraft(start!.Value)]));
            return Results[^1];
        }

        public override StructuredDispatcherDraft Build(ControlFlowStructuringState state, int? entry, ImmutableHashSet<int> component,
            ImmutableHashSet<int> allowed, int? exitStop, HashSet<int> path) => throw new InvalidOperationException();
    }

    private sealed class Assembler : IElseIfChainAssembler
    {
        public StructuredRegionDraft Region { get; } = new StructuredLoopBreakDraft();

        public int Join { get; private set; }

        public IReadOnlyList<ElseIfLink>? Links { get; private set; }

        public IReadOnlyList<StructuredSequenceDraft>? Bodies { get; private set; }

        public StructuredSequenceDraft? Remainder { get; private set; }

        public StructuredRegionDraft Assemble(ControlFlowStructuringState state, int join, IReadOnlyList<ElseIfLink> links,
            IReadOnlyList<StructuredSequenceDraft> bodies, StructuredSequenceDraft remainder)
        {
            (Join, Links, Bodies, Remainder) = (join, links, bodies, remainder);
            return Region;
        }
    }
}
