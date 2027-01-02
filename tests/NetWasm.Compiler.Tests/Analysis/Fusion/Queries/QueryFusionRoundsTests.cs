// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Fusion.Queries;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion.Queries;

using static QueryBodies;

public sealed class QueryFusionRoundsTests
{
    private static readonly ManagedMethodBody Method = new(Root, ValidatedStacks.Create().Validate(
        new ControlFlowGraphBuilderFactory().Create().Build(Lined(new CilBuilder().Return(), 0))));

    // Each goes on from where the one before it left the method.
    [Fact]
    public void ThePassesFollowTheRounds()
    {
        var inlined = Lined(new CilBuilder().Load(0).Op(CilOperation.Pop).Return(), 0);
        var (first, second) = (new Pass(), new Pass());

        var fused = new QueryFusionRounds(new Rounds(inlined), [first, second]).Inline(Method);

        Assert.Same(second.Left!.Body, fused);
        Assert.Equal((inlined, 3L * QueryFusionPass.WorkFactor, QueryFusionPass.MaximumWaste), (first.Given!.Body, first.Given.Work, first.Given.Waste));
        Assert.Same(first.Left, second.Given);
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var rounds = new Rounds(Method.Body);

        Assert.Throws<ArgumentNullException>("rounds", () => new QueryFusionRounds(null!, []));
        Assert.Throws<ArgumentNullException>("passes", () => new QueryFusionRounds(rounds, null!));
        Assert.Throws<ArgumentNullException>("method", () => new QueryFusionRounds(rounds, []).Inline(null!));
    }

    private sealed class Rounds(CilMethodBody inlined) : IInliningRounds
    {
        public CilMethodBody Inline(ManagedMethodBody method) => inlined;
    }

    private sealed class Pass : IQueryFusionPass
    {
        public QueryFusionProgress? Given { get; private set; }

        public QueryFusionProgress? Left { get; private set; }

        public QueryFusionProgress Fuse(MethodInstanceModel method, QueryFusionProgress progress)
        {
            Given = progress;
            return Left = progress with { Body = Lined(new CilBuilder().Return(), 0) };
        }
    }
}
