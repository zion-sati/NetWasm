// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.NullChecks;
using NetWasm.Compiler.Analysis.NullChecks.ByRefs;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.NullChecks.ByRefs.ByRefFixture;

namespace NetWasm.Compiler.Tests.Analysis.NullChecks.ByRefs;

public sealed class ByRefBlockEntryReaderTests
{
    private static readonly AddressWitnesses Reached = AddressWitnesses.Empty.With(LinearValue.Of(Local(0)));
    private static readonly StoredValues Held = StoredValues.Empty.Stored(Local(1), LinearValue.Of(4), Int, null);

    // 0 ldarg.0; 1 ldarg.1; 2 brtrue 4; 3 nop; 4 pop; 5 ret: blocks 0 and 1 both enter 2 with a value on the stack.
    private static readonly ValidatedControlFlowGraph Join = Flow(
        [Op(CilOperation.LoadArgument, 0), Op(CilOperation.LoadArgument, 1), Op(CilOperation.BranchIfTrue, new CilOperand.BranchTarget(4)),
            Op(CilOperation.Nop), Op(CilOperation.Pop), Op(CilOperation.Return)],
        [], [Address], [Address, Address], [Address], [Address], []);

    [Fact]
    public void AValueEveryPredecessorLeftNonNullIsNonNull()
    {
        Assert.Equal([AddressOrigin.NonNull], Enter(Join, 2, (0, Exit(AddressOrigin.Within(4))), (1, Exit(AddressOrigin.NonNull))).Stack);
        Assert.Equal([AddressOrigin.Unknown], Enter(Join, 2, (0, Exit(AddressOrigin.NonNull)), (1, Exit(Loaded(Local(0))))).Stack);
    }

    [Fact]
    public void AnUnplannedPredecessorOrOneWhoseStackWasLostLeavesItUnknown()
    {
        Assert.Equal([AddressOrigin.Unknown], Enter(Join, 2, (0, Exit(AddressOrigin.NonNull))).Stack);
        Assert.Equal([AddressOrigin.Unknown], Enter(Join, 2, (0, Exit(AddressOrigin.NonNull)), (1, Exit())).Stack);
    }

    [Fact]
    public void TheOnePredecessorsReachedAddressesAndValuesGoOn()
    {
        var entered = Enter(Join, 1, (0, Exit(AddressOrigin.NonNull)));

        Assert.True(entered.Witnesses.Proves(LinearValue.Of(Local(0))));
        Assert.Equal(LinearValue.Of(4), entered.Values.Of(Local(1), Int));
        Nothing(Enter(Join, 2, (0, Exit(AddressOrigin.NonNull)), (1, Exit(AddressOrigin.NonNull))));
        Nothing(Enter(Join, 1));
    }

    [Fact]
    public void TheMethodsStartKnowsNothing()
    {
        Nothing(Enter(Join, 0));
        // A handler starts with its exception on the stack, and nothing enters it.
        Assert.Equal([AddressOrigin.Unknown], Enter(Flow([Op(CilOperation.Pop), Op(CilOperation.Return)], [Address], []), 0).Stack);
    }

    // try { nop; leave } finally { endfinally } nop; ret: the block after is entered from the finally's end too.
    [Fact]
    public void AFinallyOnTheWayLosesWhatThePredecessorReached()
    {
        var plain = Flow([Op(CilOperation.Nop), Op(CilOperation.Nop), Op(CilOperation.Nop), Op(CilOperation.Nop), Op(CilOperation.Return)],
            [], [], [], [], []);
        var body = plain.Graph.MethodBody;
        var flow = plain with
        {
            Graph = new ControlFlowGraphBuilderFactory().Create().Build(body with
            {
                Instructions = body.Instructions
                    .SetItem(1, body.Instructions[1] with { Operation = CilOperation.Leave, Operand = new CilOperand.BranchTarget(3) })
                    .SetItem(2, body.Instructions[2] with { Operation = CilOperation.EndFinally }),
                ExceptionRegions = [new(CilExceptionRegionKind.Finally, 0, 2, 2, 1, null, null)],
            }),
        };
        var after = flow.Graph.Blocks.Single(block => block.StartOffset == 3).Index;

        Nothing(Enter(flow, after, (Assert.Single(flow.Graph.Predecessors[after]), Exit())));
    }

    [Fact]
    public void AFlowABlockAndTheExitsAreRequired()
    {
        var reader = new ByRefBlockEntryReader();
        var exits = new Dictionary<int, ByRefBlockExit>();

        Assert.Throws<ArgumentNullException>("controlFlow", () => reader.Read(null!, Join.Graph.Entry, exits));
        Assert.Throws<ArgumentNullException>("block", () => reader.Read(Join, null!, exits));
        Assert.Throws<ArgumentNullException>("exits", () => reader.Read(Join, Join.Graph.Entry, null!));
    }

    private static void Nothing(ByRefBlockState state)
    {
        Assert.True(state.Witnesses.IsEmpty);
        Assert.Null(state.Values.Of(Local(1), Int));
    }

    private static ByRefBlockExit Exit(params AddressOrigin[] stack) => new(stack, Reached, Held);

    private static ByRefBlockState Enter(ValidatedControlFlowGraph flow, int block, params (int Block, ByRefBlockExit Exit)[] exits) =>
        new ByRefBlockEntryReader().Read(flow, flow.Graph.GetBlock(block), exits.ToDictionary(exit => exit.Block, exit => exit.Exit));
}
