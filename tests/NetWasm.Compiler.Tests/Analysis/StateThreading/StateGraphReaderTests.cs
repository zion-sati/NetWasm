// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.StateThreading;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.StateThreading;

// What the walk is told of a method before it starts: where each state local is live, and the cases of its switches.
public sealed class StateGraphReaderTests
{
    [Fact]
    public void ALocalIsLiveWhereAReadComesBeforeAStore()
    {
        // 0: set in the first block, read past the loop, which does not use it. 1: read and then set in the loop.
        var graph = StateMachines.Graph(new IntegerCode()
            .Ld(1).Store(0)
            .Label("loop").Load(1).Ld(1).Op(CilOperation.Add).Store(1).Arg(0).Go(CilOperation.BranchIfTrue, "loop")
            .Ld(2).Store(1).Load(0).Load(1).Op(CilOperation.Add).Op(CilOperation.Return).Zeroed(locals: 2));

        var live = new StateLivenessReader().Read(graph, [0, 1]);

        Assert.Equal([[false, true], [true, true], [true, false]], live.Select(static block => block.ToArray()));
        Assert.Throws<ArgumentNullException>(() => new StateLivenessReader().Read(null!, [0]));
    }

    [Fact]
    public void EveryCaseOfEverySwitchIsFound()
    {
        var body = new IntegerCode()
            .Arg(0).Switch("a", "end", "end", "end").Arg(1).Switch("b", "end")
            .Label("end").Ld(0).Op(CilOperation.Return).Zeroed();

        var cases = new SwitchCaseReader().Read(body.Instructions).ByOffset;

        Assert.Equal([new(1, 0, 3), new(1, 1, 3), new(1, 2, 3)], cases.OrderBy(static item => item.Key).Take(3).Select(static item => item.Value));
        Assert.All(cases, item => Assert.Equal(
            body.Instructions[item.Value.Start + item.Value.Index * LoweredSwitchChain.CaseLength].Offset, item.Key));
    }
}
