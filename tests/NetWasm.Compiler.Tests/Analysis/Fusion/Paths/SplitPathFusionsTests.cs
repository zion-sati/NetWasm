// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Fusion.Paths;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion.Paths;

using static ObjectReplacementFixtures;

public sealed class SplitPathFusionsTests
{
    private static readonly MethodInstanceModel Root = Method(0x100, "Run", isStatic: true, Pair);
    private static readonly CilMethodBody Fused = Code();
    private static readonly CilMethodBody Split = Code();
    private static readonly IControlFlowGraphBuilder Graphs = new ControlFlowGraphBuilderFactory().Create();
    private readonly Rounds _fusions = new();
    private readonly Splits _splits = new();

    private static CilMethodBody Code() => Body(new CilBuilder().Return()) with { MethodInstance = Root };

    private SplitPathFusions Create() => new(_fusions, _splits, Graphs, ValidatedStacks.Create());

    [Fact]
    public void TheBodyIsFusedAsItIsBeforeItsPathsAreSplit()
    {
        Assert.Equal([Fused, Split], Create().Attempt(Root, Code()));
        Assert.Same(Fused, _splits.Given);
    }

    [Fact]
    public void NoPathIsSplitBeforeItIsAskedFor()
    {
        Assert.Same(Fused, Create().Attempt(Root, Code()).First());
        Assert.Null(_splits.Given);
    }

    // Before anything is asked for.
    [Fact]
    public void EveryArgumentIsRequired()
    {
        var stacks = ValidatedStacks.Create();
        Assert.Throws<ArgumentNullException>(() => new SplitPathFusions(null!, _splits, Graphs, stacks));
        Assert.Throws<ArgumentNullException>(() => new SplitPathFusions(_fusions, null!, Graphs, stacks));
        Assert.Throws<ArgumentNullException>(() => new SplitPathFusions(_fusions, _splits, null!, stacks));
        Assert.Throws<ArgumentNullException>(() => new SplitPathFusions(_fusions, _splits, Graphs, null!));
        Assert.Throws<ArgumentNullException>(() => Create().Attempt(null!, Code()));
        Assert.Throws<ArgumentNullException>(() => Create().Attempt(Root, null!));
    }

    private sealed class Rounds : IInliningRounds
    {
        public CilMethodBody Inline(ManagedMethodBody method) => Fused;
    }

    private sealed class Splits : IFusionAttempts
    {
        public CilMethodBody? Given { get; private set; }

        public IEnumerable<CilMethodBody> Attempt(MethodInstanceModel method, CilMethodBody body)
        {
            Given = body;
            return [Split];
        }
    }
}
