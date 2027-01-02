// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

using static ObjectReplacementFixtures;

public sealed class SettlingRoundsTests
{
    private static readonly IControlFlowGraphBuilder Graphs = new ControlFlowGraphBuilderFactory().Create();
    private static readonly MethodInstanceModel Root = Method(0x100, "Run", isStatic: true, Pair);

    // Each adds to the stack, so the second is seen to get what the first left.
    private sealed class Adds(int slots) : IInliningRounds
    {
        public CilMethodBody Inline(ManagedMethodBody method) => method.Body with { MaxStack = method.Body.MaxStack * 10 + slots };
    }

    [Fact]
    public void WhatTheRoundsLeaveIsExposed()
    {
        var body = Body(new CilBuilder().Return()) with { MethodInstance = Root, MaxStack = 1 };
        var stacks = ValidatedStacks.Create();
        ManagedMethodBody method = new(Root, stacks.Validate(Graphs.Build(body)));

        Assert.Equal(123, new SettlingRounds(new Adds(2), new Adds(3), Graphs, stacks).Inline(method).MaxStack);
        Assert.Throws<ArgumentNullException>(() => new SettlingRounds(null!, new Adds(3), Graphs, stacks));
        Assert.Throws<ArgumentNullException>(() => new SettlingRounds(new Adds(2), null!, Graphs, stacks));
        Assert.Throws<ArgumentNullException>(() => new SettlingRounds(new Adds(2), new Adds(3), null!, stacks));
        Assert.Throws<ArgumentNullException>(() => new SettlingRounds(new Adds(2), new Adds(3), Graphs, null!));
        Assert.Throws<ArgumentNullException>(() => new SettlingRounds(new Adds(2), new Adds(3), Graphs, stacks).Inline(null!));
    }
}
