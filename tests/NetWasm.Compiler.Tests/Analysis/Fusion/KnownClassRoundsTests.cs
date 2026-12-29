// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

using static ObjectReplacementFixtures;

public sealed class KnownClassRoundsTests
{
    private static readonly IControlFlowGraphBuilder Graphs = new ControlFlowGraphBuilderFactory().Create();
    private static readonly MethodInstanceModel Root = Method(0x100, "Run", isStatic: true, Pair);

    // Each adds a digit to the stack, so the order they run in shows.
    private sealed class Adds(int digit) : IInliningRounds, IMethodSpecializer
    {
        public CilMethodBody Inline(ManagedMethodBody method) => Rewrite(method.Body);

        public CilMethodBody Rewrite(CilMethodBody body) => digit == 0 ? body : body with { MaxStack = body.MaxStack * 10 + digit };
    }

    // The calls a known class decides are exposed before the rounds; a body without one goes to the rounds as it is.
    [Theory]
    [InlineData(2, 1234)]
    [InlineData(0, 14)]
    public void WhatAKnownClassDecidesIsExposedFirst(int rule, int expected)
    {
        var stacks = ValidatedStacks.Create();
        var rounds = new KnownClassRounds(new Adds(rule), new Adds(3), new Adds(4), Graphs, stacks);

        Assert.Equal(expected, rounds.Inline(new(Root, stacks.Validate(Graphs.Build(
            Body(new CilBuilder().Return()) with { MethodInstance = Root, MaxStack = 1 })))).MaxStack);
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var (adds, stacks) = (new Adds(1), ValidatedStacks.Create());

        Assert.Throws<ArgumentNullException>(() => new KnownClassRounds(null!, adds, adds, Graphs, stacks));
        Assert.Throws<ArgumentNullException>(() => new KnownClassRounds(adds, null!, adds, Graphs, stacks));
        Assert.Throws<ArgumentNullException>(() => new KnownClassRounds(adds, adds, null!, Graphs, stacks));
        Assert.Throws<ArgumentNullException>(() => new KnownClassRounds(adds, adds, adds, null!, stacks));
        Assert.Throws<ArgumentNullException>(() => new KnownClassRounds(adds, adds, adds, Graphs, null!));
        Assert.Throws<ArgumentNullException>(() => new KnownClassRounds(adds, adds, adds, Graphs, stacks).Inline(null!));
    }
}
