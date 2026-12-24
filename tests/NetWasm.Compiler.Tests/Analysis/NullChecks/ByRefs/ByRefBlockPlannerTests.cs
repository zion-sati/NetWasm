// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.NullChecks.ByRefs;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.NullChecks.ByRefs.ByRefFixture;

namespace NetWasm.Compiler.Tests.Analysis.NullChecks.ByRefs;

public sealed class ByRefBlockPlannerTests
{
    private readonly Actors _actors = new();

    // Each instruction's access is recorded, then its stack carried on, with a load's kind read off the next stack.
    [Fact]
    public void EachInstructionIsRecordedThenTransferred()
    {
        var state = State();
        Plan(state, Flow([Op(CilOperation.LoadLocal, 0), Op(CilOperation.LoadArgument, 0), Op(CilOperation.Nop), Op(CilOperation.Return)],
            [], [Native], [Native, Address], [Native, Address]));

        Assert.Equal(["record 0:0", "transfer LoadLocal NativeInt", "record 1:1", "transfer LoadArgument ManagedAddress",
            "record 2:2", "transfer Nop ", "record 3:2", "transfer Return "], _actors.Calls);
        Assert.Equal([AddressOrigin.Unknown, AddressOrigin.Unknown], state.Stack);
    }

    // A load whose next instruction has no stack, or an empty one, or that ends its block.
    [Fact]
    public void ALoadWhoseKindNothingShowsHasNone()
    {
        Plan(State(), Flow([Op(CilOperation.LoadLocal, 0), Op(CilOperation.LoadLocal, 0), Op(CilOperation.Nop), Op(CilOperation.LoadLocal, 0),
            Op(CilOperation.Branch, new CilOperand.BranchTarget(3))], [], null, [], []));

        Assert.Equal(["record 0:0", "transfer LoadLocal ", "record 2:0", "transfer Nop "], _actors.Calls);
        _actors.Calls.Clear();

        var flow = Flow([Op(CilOperation.LoadLocal, 0), Op(CilOperation.LoadLocal, 0), Op(CilOperation.Return)], [], [], []);
        Plan(State(), flow);
        Plan(State(), flow, new(0, 0, [flow.Graph.Blocks[0].Instructions[0]]));

        Assert.All(_actors.Calls.Where(call => call.StartsWith("transfer", StringComparison.Ordinal)), call => Assert.EndsWith(" ", call));
    }

    [Fact]
    public void AStackTheTrackingLostStartsUnknownAtItsDepth()
    {
        var state = State(AddressOrigin.NonNull);
        Plan(state, Flow([Op(CilOperation.Nop), Op(CilOperation.Return)], [Address, Address], [Address, Address]));

        Assert.Equal([AddressOrigin.Unknown, AddressOrigin.Unknown], state.Stack);
    }

    [Fact]
    public void AnInstructionWithoutAStackIsSkippedAndLosesIt()
    {
        var state = State(AddressOrigin.NonNull);
        Plan(state, Flow([Op(CilOperation.Return)]));

        Assert.Empty(state.Stack);
        Assert.Empty(_actors.Calls);
    }

    [Fact]
    public void AFlowABlockAndItsStateAreRequired()
    {
        var planner = new ByRefBlockPlanner(_actors, _actors);
        var flow = Flow([Op(CilOperation.Return)]);

        Assert.Throws<ArgumentNullException>("controlFlow", () => planner.Plan(null!, flow.Graph.Entry, State(), Facts(), new()));
        Assert.Throws<ArgumentNullException>("block", () => planner.Plan(flow, null!, State(), Facts(), new()));
        Assert.Throws<ArgumentNullException>("state", () => planner.Plan(flow, flow.Graph.Entry, null!, Facts(), new()));
    }

    private void Plan(ByRefBlockState state, ValidatedControlFlowGraph flow, BasicBlock? block = null) =>
        new ByRefBlockPlanner(_actors, _actors).Plan(flow, block ?? flow.Graph.Entry, state, Facts(), new());

    private sealed class Actors : IByRefAccessRecorder, IByRefStackTransfer
    {
        public List<string> Calls { get; } = [];

        public void Record(BasicBlock block, int index, ImmutableArray<CliValueKind> stack, ByRefBlockState state, ByRefEvidence evidence)
        {
            Assert.Equal(stack.Length, state.Stack.Count);
            Calls.Add($"record {index}:{stack.Length}");
        }

        public void Transfer(CilInstruction instruction, ImmutableArray<CliValueKind> stack, CliValueKind? pushed, int block,
            ByRefBlockState state, ByRefMethodFacts facts, ByRefEvidence evidence) =>
            Calls.Add($"transfer {instruction.Operation} {pushed}");
    }
}
