// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Fusion.Paths;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Tests.Analysis.Fusion.Paths;

using static ObjectReplacementFixtures;
using static ShownBodies;
using static JoinedBodies;

public sealed class ObjectPathSplitterTests
{
    private static readonly IControlFlowGraphBuilder Graphs = new ControlFlowGraphBuilderFactory().Create();
    private readonly Parts _parts = new();

    private CilMethodBody Split(CilMethodBody body) =>
        new ObjectPathSplitter(Graphs, ValidatedStacks.Create(), _parts, _parts, _parts, _parts, _parts, _parts).Split(body);

    private static CilMethodBody Code() => Body(Joined().Op(CilOperation.Pop).Return());

    [Fact]
    public void TheFirstRunWithAnEndIsCopiedAndTheBlocksPutInOrder()
    {
        _parts.Joins = [new(1, 2), new(4, 5)];
        _parts.Ends[5] = 6;
        var body = Code();

        Assert.Equal("Nop Return", Show(Split(body)));
        Assert.Equal(["last 2 7", "end 2 3 7", "last 5 7", "end 5 6 7", "locals 5 6", "copy 5 6 2", "layout"], _parts.Steps);
    }

    [Fact]
    public void ABodyWithoutOneStays()
    {
        var body = Code();

        Assert.Same(body, Split(body));
        _parts.Joins = [new(4, 5)];
        Assert.Same(body, Split(body));
    }

    [Fact]
    public void ALongBodyIsReadUpToTheLimit()
    {
        var code = Joined().Op(CilOperation.Pop);
        for (var index = 0; index < ObjectPathSplitter.MaximumLength; index++) code.Op(CilOperation.Nop);
        _parts.Joins = [new(4, 5)];
        Split(Body(code.Return()));

        Assert.Equal($"last 5 {5 + ObjectPathSplitter.MaximumLength}", _parts.Steps[0]);
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var stacks = ValidatedStacks.Create();
        Assert.Throws<ArgumentNullException>(() => new ObjectPathSplitter(null!, stacks, _parts, _parts, _parts, _parts, _parts, _parts));
        Assert.Throws<ArgumentNullException>(() => new ObjectPathSplitter(Graphs, null!, _parts, _parts, _parts, _parts, _parts, _parts));
        Assert.Throws<ArgumentNullException>(() => new ObjectPathSplitter(Graphs, stacks, null!, _parts, _parts, _parts, _parts, _parts));
        Assert.Throws<ArgumentNullException>(() => new ObjectPathSplitter(Graphs, stacks, _parts, null!, _parts, _parts, _parts, _parts));
        Assert.Throws<ArgumentNullException>(() => new ObjectPathSplitter(Graphs, stacks, _parts, _parts, null!, _parts, _parts, _parts));
        Assert.Throws<ArgumentNullException>(() => new ObjectPathSplitter(Graphs, stacks, _parts, _parts, _parts, null!, _parts, _parts));
        Assert.Throws<ArgumentNullException>(() => new ObjectPathSplitter(Graphs, stacks, _parts, _parts, _parts, _parts, null!, _parts));
        Assert.Throws<ArgumentNullException>(() => new ObjectPathSplitter(Graphs, stacks, _parts, _parts, _parts, _parts, _parts, null!));
        Assert.Throws<ArgumentNullException>(() => Split(null!));
    }

    private sealed class Parts : IJoinedAllocationFinder, IJoinedValueUseFinder, IPathEndFinder, IPathLocalFinder, IPathCopier, IMethodRewriteRule
    {
        public ImmutableArray<JoinedAllocation> Joins { get; set; } = [];

        public Dictionary<int, int> Ends { get; } = [];

        public List<string> Steps { get; } = [];

        public ImmutableArray<JoinedAllocation> Find(ValidatedControlFlowGraph validated) => Joins;

        public int FindLast(ValidatedControlFlowGraph validated, int join, int limit)
        {
            Steps.Add($"last {join} {limit}");
            return join + 1;
        }

        public int? Find(CilMethodBody body, int first, int last, int limit)
        {
            Steps.Add($"end {first} {last} {limit}");
            return Ends.TryGetValue(first, out var end) ? end : null;
        }

        public ImmutableArray<int> Find(ControlFlowGraph graph, int join, int end)
        {
            Steps.Add($"locals {join} {end}");
            return [2];
        }

        public CilMethodBody Copy(CilMethodBody body, JoinedAllocation allocation, int end, ImmutableArray<int> own)
        {
            Steps.Add($"copy {allocation.Join} {end} {string.Join(',', own)}");
            return Body(new CilBuilder().Return());
        }

        public CilMethodBody Rewrite(CilMethodBody body)
        {
            Steps.Add("layout");
            Assert.Equal("Return", Show(body));
            return Body(new CilBuilder().Op(CilOperation.Nop).Return());
        }
    }
}
