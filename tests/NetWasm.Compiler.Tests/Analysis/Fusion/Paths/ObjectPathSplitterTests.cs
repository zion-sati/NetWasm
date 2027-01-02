// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Fusion.Paths;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Fusion.Queries;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Tests.Analysis.Fusion.Paths;

using static QueryBodies;
using static ShownBodies;

// Each copy adds a nop at the front, and the objects are where the bodies' lines say.
public sealed class ObjectPathSplitterTests
{
    private static readonly IControlFlowGraphBuilder Graphs = new ControlFlowGraphBuilderFactory().Create();
    private readonly Parts _parts = new();

    private CilMethodBody Split(CilMethodBody body, params ImmutableHashSet<int>[] owners) =>
        new ObjectPathSplitter(Graphs, ValidatedStacks.Create(), _parts, _parts, _parts, [.. owners]).Split(body);

    private static CilMethodBody Code() => Lined(new CilBuilder().Op(CilOperation.Nop).Op(CilOperation.Nop).Op(CilOperation.Nop).Return(), 40, 50, 60);

    [Fact]
    public void TheFirstRunThatCanBeCopiedIsAndTheBlocksPutInOrder()
    {
        _parts.Lines = [40, 50, 60];
        _parts.Long = [40];

        Assert.Equal("Return", Show(Split(Code(), [40, 50, 60])));
        Assert.Equal(["40", "50", "layout"], _parts.Steps);
    }

    // The second is looked for in the body the first split left.
    [Fact]
    public void EachQueryHasOnePathSplit()
    {
        _parts.Lines = [40, 50, 60];

        Split(Code(), [60], [40, 50]);

        Assert.Equal(["60", "40", "layout"], _parts.Steps);
        Assert.Equal([4, 5], _parts.Lengths);
    }

    [Fact]
    public void ABodyWithoutOneStays()
    {
        var body = Code();

        Assert.Same(body, Split(body, [40]));
        _parts.Lines = [40, 50];
        _parts.Long = [40];
        Assert.Same(body, Split(body, [40]));
        Assert.Equal(["40"], _parts.Steps);
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var stacks = ValidatedStacks.Create();
        Assert.Throws<ArgumentNullException>("graphs", () => new ObjectPathSplitter(null!, stacks, _parts, _parts, _parts, []));
        Assert.Throws<ArgumentNullException>("stacks", () => new ObjectPathSplitter(Graphs, null!, _parts, _parts, _parts, []));
        Assert.Throws<ArgumentNullException>("joins", () => new ObjectPathSplitter(Graphs, stacks, null!, _parts, _parts, []));
        Assert.Throws<ArgumentNullException>("paths", () => new ObjectPathSplitter(Graphs, stacks, _parts, null!, _parts, []));
        Assert.Throws<ArgumentNullException>("layout", () => new ObjectPathSplitter(Graphs, stacks, _parts, _parts, null!, []));
        Assert.Throws<ArgumentNullException>("body", () => Split(null!));
    }

    private sealed class Parts : IJoinedAllocationFinder, IAllocationPathCopier, IMethodRewriteRule
    {
        // The lines of the objects that meet another value, and of those whose path is too long.
        public int[] Lines { get; set; } = [];

        public int[] Long { get; set; } = [];

        public List<string> Steps { get; } = [];

        public List<int> Lengths { get; } = [];

        public ImmutableArray<JoinedAllocation> Find(ValidatedControlFlowGraph validated)
        {
            var instructions = validated.Graph.MethodBody.Instructions;
            return [.. Lines.Select(line => new JoinedAllocation(instructions.IndexOf(instructions.First(instruction => instruction.LineOffset == line)), 0))];
        }

        public CilMethodBody? Copy(ValidatedControlFlowGraph validated, JoinedAllocation allocation)
        {
            var body = validated.Graph.MethodBody;
            var line = body.Instructions[allocation.End].LineOffset;
            Steps.Add($"{line}");
            Lengths.Add(body.Instructions.Length);
            return Long.Contains(line) ? null : Lined(
                new CilBuilder().Op(CilOperation.Nop).Op(CilOperation.Nop).Op(CilOperation.Nop).Op(CilOperation.Nop).Return(), 0, 40, 50, 60);
        }

        public CilMethodBody Rewrite(CilMethodBody body)
        {
            Steps.Add("layout");
            return Lined(new CilBuilder().Return(), 0);
        }
    }
}
