// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.EntryInitialization;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using static NetWasm.Compiler.Tests.Analysis.EntryInitialization.EntryInitializationFixture;

namespace NetWasm.Compiler.Tests.Analysis.EntryInitialization;

public sealed class EntryCheckPlannerTests
{
    private readonly Program _program = new();

    [Fact]
    public void ChecksMoveWhileEachIsFirstOnEveryPathAndInitializesOnAccess()
    {
        var other = new StaticFieldOwner(new(Assembly, 0x02000004), null);
        _program.Types[other] = TypeInitialization.OnAccess;
        var state = State();

        Assert.Equal([1, 2], Plan(state, Op(CilOperation.Nop), Access(A), Access(other), Access(A), Access(B), Op(CilOperation.Return)));
        Assert.Contains(A.InitializationKey, state.Checked);
        Assert.Contains(other.InitializationKey, state.Checked);
        Assert.DoesNotContain(B.InitializationKey, state.Checked);
    }

    [Fact]
    public void SomethingObservableOrAnExitEndsTheWalk()
    {
        Assert.Empty(Plan(State(), Op(CilOperation.Call), Access(A), Op(CilOperation.Return)));
        Assert.Equal([0], Plan(State(), Access(A), Op(CilOperation.Call), Op(CilOperation.Return)));
        Assert.Empty(Plan(State(), Access(Plain), Op(CilOperation.Return)));
    }

    // 0 brtrue 3; 1 A; 2 br 4; 3 the other arm's access; 4 ret.
    [Fact]
    public void EveryPathReachesTheSameTypeFirst()
    {
        var state = State();
        var plan = Plan(state, Arms(A));

        Assert.True(Assert.Single(plan) is 1 or 3);
        Assert.Empty(Plan(State(), Arms(B)));

        static CilInstruction[] Arms(StaticFieldOwner other) =>
            [Branch(CilOperation.BranchIfTrue, 3), Access(A), Branch(CilOperation.Branch, 4), Access(other), Op(CilOperation.Return)];
    }

    [Fact]
    public void ALoopEndsTheWalk() =>
        Assert.Empty(Plan(State(), Op(CilOperation.Nop), Branch(CilOperation.BranchIfTrue, 1), Access(A), Op(CilOperation.Return)));

    [Fact]
    public void AGraphItsWalkAndAStateAreRequired()
    {
        var graph = Graph(Op(CilOperation.Return));
        var walk = new DepthFirstWalker().Walk(graph);

        Assert.Throws<ArgumentNullException>("graph", () => Planner().Plan(null!, walk, State()));
        Assert.Throws<ArgumentNullException>("walk", () => Planner().Plan(graph, null!, State()));
        Assert.Throws<ArgumentNullException>("state", () => Planner().Plan(graph, walk, null!));
    }

    private EntryCheckPlanner Planner() => new(_program, _program, _program, _program, _program);

    private IEnumerable<int> Plan(EntryInitializationState state, params CilInstruction[] code)
    {
        var graph = Graph(code);
        return Planner().Plan(graph, new DepthFirstWalker().Walk(graph), state).Select(access => access.Offset);
    }
}
