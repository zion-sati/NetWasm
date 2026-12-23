// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.EntryInitialization;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using static NetWasm.Compiler.Tests.Analysis.EntryInitialization.EntryInitializationFixture;

namespace NetWasm.Compiler.Tests.Analysis.EntryInitialization;

public sealed class LoopCheckPlannerTests
{
    private readonly Planners _actors = new();

    // 0 nop; 1 br 3; 2 body; 3 test; 4 brtrue 2; 5 ret: blocks 0 (the entry), 1 (the body), 2 (the header), 3.
    private static readonly CilInstruction[] Loop = [Op(CilOperation.Nop), Branch(CilOperation.Branch, 3), Op(CilOperation.Nop),
        Op(CilOperation.LoadLocal), Branch(CilOperation.BranchIfTrue, 2), Op(CilOperation.Return)];

    [Fact]
    public void AHeaderWhosePathsReachATypeFirstIsCheckedBeforeTheEntrysBranch()
    {
        var plan = Plan(Loop, null, null, Access(A), null);

        Assert.Equal([$"check {A.Type}", "Branch 3"], Written(plan[1]));
        Assert.Single(plan);
        Assert.Empty(Plan(Loop, null, null, Access(B), null));
    }

    // The test runs once more before the loop: it leaves where the header would, or checks and enters.
    [Fact]
    public void ABodyWhosePathsReachATypeFirstIsCheckedAfterACopyOfTheTest()
    {
        var plan = Plan(Loop, null, Access(A), null, null);

        Assert.Equal(["LoadLocal", "BranchIfTrue local 3", "Branch 5", $"check {A.Type}", "Branch 3"], Written(plan[1]));
        Assert.Empty(Plan(Loop, null, Access(B), null, null));
        Assert.Empty(Plan(Loop, null, null, null, null));
        _actors.Repeatable = false;
        Assert.Empty(Plan(Loop, null, Access(A), null, null));
    }

    [Fact]
    public void AnEntryThatChecksAlreadyIsLeftAlone()
    {
        CilInstruction[] Entered(CilOperation first, CilOperation second) => [Access(A, first), Op(second), Branch(CilOperation.Branch, 4),
            Op(CilOperation.Nop), Branch(CilOperation.BranchIfTrue, 3), Op(CilOperation.Return)];

        Assert.Empty(Plan(Entered(CilOperation.LoadStaticFieldAddress, CilOperation.Pop), null, null, Access(A), null));
        Assert.NotEmpty(Plan(Entered(CilOperation.LoadStaticField, CilOperation.Pop), null, null, Access(A), null));
        Assert.NotEmpty(Plan(Entered(CilOperation.LoadStaticFieldAddress, CilOperation.Nop), null, null, Access(A), null));
    }

    // A loop entered by falling into its header, or from two blocks, or whose test does not branch back into a body
    // between the entry's branch and the header.
    [Fact]
    public void ALoopOfAnotherShapeKeepsItsChecks()
    {
        Assert.Empty(Plan([Op(CilOperation.Nop), Branch(CilOperation.BranchIfTrue, 1), Op(CilOperation.Return)], null, Access(A), null));
        Assert.Empty(Plan([Branch(CilOperation.BranchIfTrue, 2), Op(CilOperation.Nop), Branch(CilOperation.BranchIfTrue, 2), Op(CilOperation.Return)],
            null, null, Access(A), null));
        // 0 br 1; 1 nop; 2 br 1: the header's own branch is not a test.
        Assert.Empty(Plan([Branch(CilOperation.Branch, 1), Op(CilOperation.Nop), Branch(CilOperation.Branch, 1)], null, null));
        // 0 br 1; 1 load; 2 brtrue 1; 3 ret: the test branches to the header itself.
        Assert.Empty(Plan([Branch(CilOperation.Branch, 1), Op(CilOperation.LoadLocal), Branch(CilOperation.BranchIfTrue, 1), Op(CilOperation.Return)],
            null, null, Access(A)));
        // 0 br 3; 1 the body; 2 br 4; 3 br 4; 4 load; 5 brtrue 1; 6 ret: the body lies before the entry's branch.
        Assert.Empty(Plan([Branch(CilOperation.Branch, 3), Op(CilOperation.Nop), Branch(CilOperation.Branch, 4), Branch(CilOperation.Branch, 4),
            Op(CilOperation.LoadLocal), Branch(CilOperation.BranchIfTrue, 1), Op(CilOperation.Return)], null, Access(A), null, null, null));
    }

    // 0 load; 1 brtrue 0; 2 ret; 3 br 0: the block that jumps to the loop never runs, and the caller enters the loop itself.
    [Fact]
    public void ALoopThatStartsTheMethodKeepsItsChecks() => Assert.Empty(Plan(
        [Op(CilOperation.LoadLocal), Branch(CilOperation.BranchIfTrue, 0), Op(CilOperation.Return), Branch(CilOperation.Branch, 0)],
        Access(A), null, null));

    [Fact]
    public void AGraphItsWalkAndTheFirstAccessesAreRequired()
    {
        var graph = Graph(Loop);
        var walk = new DepthFirstWalker().Walk(graph);

        Assert.Throws<ArgumentNullException>("graph", () => Planner().Plan(null!, walk, []));
        Assert.Throws<ArgumentNullException>("walk", () => Planner().Plan(graph, null!, []));
        Assert.Throws<ArgumentNullException>("first", () => Planner().Plan(graph, walk, null!));
    }

    private LoopCheckPlanner Planner()
    {
        var program = new Program();
        return new(program, program, _actors, _actors);
    }

    private IReadOnlyDictionary<int, List<CilInstruction>> Plan(CilInstruction[] code, params CilInstruction?[] first)
    {
        var graph = Graph(code);
        Assert.Equal(graph.Blocks.Length, first.Length);
        return Planner().Plan(graph, new DepthFirstWalker().Walk(graph), first);
    }

    private static IEnumerable<string> Written(List<CilInstruction> placed) => placed.Select(instruction => instruction.Operand switch
    {
        CilOperand.Entity { Key: var type } => $"check {type}",
        CilOperand.BranchTarget { Offset: >= 0 and var target } => $"{instruction.Operation} {target}",
        CilOperand.BranchTarget => $"{instruction.Operation} local 3",
        _ => $"{instruction.Operation}",
    });

    private sealed class Planners : IRepeatableTestDecider, IInitializationCheckWriter
    {
        public bool Repeatable { get; set; } = true;

        public bool IsRepeatable(IReadOnlyList<CilInstruction> header) => Repeatable;

        public IReadOnlyList<CilInstruction> Write(CilInstruction access) => [access];
    }
}
