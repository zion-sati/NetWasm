// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Analysis.Fusion.Paths;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion.Paths;

using static ObjectReplacementFixtures;

public sealed class JoinedObjectRoundsTests
{
    private static readonly MethodInstanceModel Root = Method(0x100, "Run", isStatic: true, Pair);
    private static readonly IControlFlowGraphBuilder Graphs = new ControlFlowGraphBuilderFactory().Create();
    private readonly CilMethodBody _inlined = Code();
    private readonly Joins _joins = new();
    private readonly Splits _splits = new();
    private readonly Decider _gains = new();

    private static CilMethodBody Code() => Body(new CilBuilder().Return()) with { MethodInstance = Root };

    private JoinedObjectRounds Create() => new(new Rounds(_inlined), Graphs, ValidatedStacks.Create(), _joins, _splits, _gains);

    private CilMethodBody Inline() => Create().Inline(new(Root, ValidatedStacks.Create().Validate(Graphs.Build(Code()))));

    [Fact]
    public void ABodyWhereNoObjectMeetsAnotherValueStaysAsTheRoundsLeftIt()
    {
        _joins.Left = 0;

        Assert.Same(_inlined, Inline());
        Assert.Empty(_splits.Given);
    }

    [Fact]
    public void ABodyNoSplitGainsAnythingInStaysAsTheRoundsLeftIt()
    {
        _gains.Gaining = [];

        Assert.Same(_inlined, Inline());
        Assert.Equal([_inlined], _splits.Given);
    }

    // The next object is looked for in the body the first split left.
    [Fact]
    public void TheFirstSplitThatGainsIsKeptForEachObject()
    {
        _joins.Left = 2;
        _gains.Gaining = [_splits.Bodies[1]];

        Assert.Same(_splits.Bodies[1], Inline());
        Assert.Equal([_inlined, _splits.Bodies[1]], _splits.Given);
        Assert.Equal([(_inlined, _splits.Bodies[0]), (_inlined, _splits.Bodies[1])], _gains.Asked.Take(2));
    }

    [Fact]
    public void TheSplitsKeptAreBounded()
    {
        _joins.Left = 100;
        _gains.Gaining = [.. _splits.Bodies];

        Assert.Same(_splits.Bodies[0], Inline());
        Assert.Equal(JoinedObjectRounds.MaximumSplits, _splits.Given.Count);
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var rounds = new Rounds(_inlined);
        var stacks = ValidatedStacks.Create();
        Assert.Throws<ArgumentNullException>(() => new JoinedObjectRounds(null!, Graphs, stacks, _joins, _splits, _gains));
        Assert.Throws<ArgumentNullException>(() => new JoinedObjectRounds(rounds, null!, stacks, _joins, _splits, _gains));
        Assert.Throws<ArgumentNullException>(() => new JoinedObjectRounds(rounds, Graphs, null!, _joins, _splits, _gains));
        Assert.Throws<ArgumentNullException>(() => new JoinedObjectRounds(rounds, Graphs, stacks, null!, _splits, _gains));
        Assert.Throws<ArgumentNullException>(() => new JoinedObjectRounds(rounds, Graphs, stacks, _joins, null!, _gains));
        Assert.Throws<ArgumentNullException>(() => new JoinedObjectRounds(rounds, Graphs, stacks, _joins, _splits, null!));
        Assert.Throws<ArgumentNullException>(() => Create().Inline(null!));
    }

    private sealed class Rounds(CilMethodBody inlined) : IInliningRounds
    {
        public CilMethodBody Inline(ManagedMethodBody method) => inlined;
    }

    private sealed class Joins : IJoinedAllocationFinder
    {
        public int Left { get; set; } = 1;

        public ImmutableArray<JoinedAllocation> Find(ValidatedControlFlowGraph validated) => Left-- > 0 ? [new(0, 1)] : [];
    }

    private sealed class Splits : IFusionAttempts
    {
        public CilMethodBody[] Bodies { get; } = [Code(), Code()];

        public List<CilMethodBody> Given { get; } = [];

        public IEnumerable<CilMethodBody> Attempt(MethodInstanceModel method, CilMethodBody body)
        {
            Given.Add(body);
            return Bodies;
        }
    }

    private sealed class Decider : IFusionGainDecider
    {
        public CilMethodBody[] Gaining { get; set; } = [];

        public List<(CilMethodBody Before, CilMethodBody Fused)> Asked { get; } = [];

        public bool Gains(CilMethodBody before, CilMethodBody fused)
        {
            Asked.Add((before, fused));
            return Gaining.Contains(fused, ReferenceEqualityComparer.Instance);
        }
    }
}
