// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.EntryInitialization;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using static NetWasm.Compiler.Tests.Analysis.EntryInitialization.EntryInitializationFixture;

namespace NetWasm.Compiler.Tests.Analysis.EntryInitialization;

public sealed class FirstStaticAccessFinderTests
{
    private readonly Program _program = new();

    [Fact]
    public void ABlocksOwnFirstPendingAccessIsItsFirst()
    {
        Assert.Equal(["2"], Find([], Op(CilOperation.Nop), Access(Plain), Access(A), Access(B), Op(CilOperation.Return)));
        Assert.Equal(["3"], Find([A], Op(CilOperation.Nop), Access(Plain), Access(A), Access(B), Op(CilOperation.Return)));
        Assert.Equal([""], Find([], Op(CilOperation.Call), Access(A), Op(CilOperation.Return)));
        Assert.Equal([""], Find([], Op(CilOperation.Return)));
    }

    // 0 brtrue 3; 1 A; 2 br 4; 3 the other arm; 4 ret. The first block's is the one the branch reaches.
    [Theory]
    [InlineData("the same type", "3,1,3,")]
    [InlineData("another type", ",1,3,")]
    [InlineData("nothing", ",1,,")]
    public void PathsAgreeOnTheTypeTheyReachFirst(string arm, string expected) =>
        Assert.Equal(expected.Split(','), Find([], Branch(CilOperation.BranchIfTrue, 3), Access(A), Branch(CilOperation.Branch, 4),
            arm switch { "the same type" => Access(A), "another type" => Access(B), _ => Op(CilOperation.Nop) }, Op(CilOperation.Return)));

    // 0 nop; 1 brtrue 1; 2 A; 3 ret: the edge back into the loop ends the path that takes it.
    [Fact]
    public void AnEdgeBackIntoALoopEndsItsPath() =>
        Assert.Equal(["", "", "2"], Find([], Op(CilOperation.Nop), Branch(CilOperation.BranchIfTrue, 1), Access(A), Op(CilOperation.Return)));

    [Fact]
    public void AGraphAndItsWalkAreRequired()
    {
        var finder = new FirstStaticAccessFinder(_program, _program, _program, _program);
        var graph = Graph(Op(CilOperation.Return));

        Assert.Throws<ArgumentNullException>("graph", () => finder.Find(null!, new DepthFirstWalker().Walk(graph), State()));
        Assert.Throws<ArgumentNullException>("walk", () => finder.Find(graph, null!, State()));
    }

    // The offset of each block's first access, empty for none.
    private IEnumerable<string> Find(StaticFieldOwner[] checkedOwners, params CilInstruction[] code)
    {
        var graph = Graph(code);
        return new FirstStaticAccessFinder(_program, _program, _program, _program)
            .Find(graph, new DepthFirstWalker().Walk(graph), State(checkedOwners)).Select(access => $"{access?.Offset}");
    }
}
