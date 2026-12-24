// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.StateMachines.StateMachineFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.StateMachines;

public sealed class StateReadFolderTests
{
    private static readonly StateSet States = new([-1]);

    private readonly Folds _folds = new();

    private (StateFold Fold, MoveNextRewrite Rewrite) Fold(ImmutableArray<CilInstruction> body)
    {
        var rewrite = new MoveNextRewrite(body.Length);
        return (new StateReadFolder(_folds, _folds, new InstructionDropper(), new KeptInstructionDecider()).Fold(body, 0, Positions(body), rewrite, States), rewrite);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnOutcomeEveryStateSharesReplacesTheTest(bool taken)
    {
        _folds.Test = new(taken ? StateTestOutcome.Always(To(4)) : StateTestOutcome.Never, 3);

        var (fold, rewrite) = Fold(Read((CilOperation.LoadInt32, Constant(1)), (CilOperation.BranchIfEqual, To(4))));

        Assert.Equal(StateFold.Folded, fold);
        Assert.Equal([0, 1, 2], Marked(rewrite.Removed));
        Assert.Equal([1, 2], Marked(rewrite.Blocked));
        Assert.Equal(taken ? To(4) : null, Branched(rewrite));
        Assert.Equal([("test", 1, 0)], _folds.Asked);
    }

    [Fact]
    public void AnOutcomeTheStatesDifferInKeepsTheTest()
    {
        _folds.Test = new(StateTestOutcome.Either, 2);

        var (fold, rewrite) = Fold(Read((CilOperation.BranchIfTrue, To(4))));

        Assert.Equal(StateFold.Kept, fold);
        Assert.Empty(Marked(rewrite.Removed));
    }

    // A test the reader does not know, a branch to an offset the body does not have, and a target that is no offset.
    [Fact]
    public void AnUnknownTestOrTargetIsUnmatched()
    {
        var body = Read((CilOperation.BranchIfTrue, To(4)));
        Assert.Equal(StateFold.Unmatched, Fold(body).Fold);
        _folds.Test = new(StateTestOutcome.Always(To(99)), 2);
        Assert.Equal(StateFold.Unmatched, Fold(body).Fold);
        _folds.Test = new(StateTestOutcome.Always(None), 2);
        Assert.Equal(StateFold.Unmatched, Fold(body).Fold);
    }

    // `ldc.i4 5; sub` before the test shifts the state; a constant that is not subtracted is the test's own.
    [Fact]
    public void AShiftBeforeTheTestIsReadWithIt()
    {
        Fold(Read((CilOperation.LoadInt32, Constant(5)), (CilOperation.Subtract, None), (CilOperation.Pop, None)));
        Fold(Read((CilOperation.LoadInt32, Constant(5)), (CilOperation.Add, None)));
        Fold(Read((CilOperation.LoadLocal, Slot(1)), (CilOperation.Subtract, None)));

        Assert.Equal([("test", 3, 5), ("test", 1, 0), ("test", 1, 0)], _folds.Asked);
    }

    [Fact]
    public void ASwitchChainIsTheChainFolders()
    {
        Assert.Equal(StateFold.Kept, Fold(Read((CilOperation.Duplicate, None))).Fold);
        Assert.Equal(StateFold.Kept, Fold(Read((CilOperation.LoadInt32, Constant(5)), (CilOperation.Subtract, None), (CilOperation.Duplicate, None))).Fold);

        Assert.Equal([("chain", 1, 0), ("chain", 3, 5)], _folds.Asked);
    }

    [Fact]
    public void AReadWithNothingAfterItIsUnmatched()
    {
        Assert.Equal(StateFold.Unmatched, Fold(Code((CilOperation.LoadLocal, Slot(0)))).Fold);
        Assert.Equal(StateFold.Unmatched, Fold(Code((CilOperation.LoadLocal, Slot(0)), (CilOperation.LoadInt32, Constant(5)),
            (CilOperation.Subtract, None))).Fold);
        Assert.Empty(_folds.Asked);
    }

    [Fact]
    public void PositionsAndARewriteAreRequired()
    {
        Assert.Throws<ArgumentNullException>("positions", () => new StateReadFolder(_folds, _folds, new InstructionDropper(), new KeptInstructionDecider()).Fold([], 0, null!, new(0), States));
        Assert.Throws<ArgumentNullException>("rewrite", () => new StateReadFolder(_folds, _folds, new InstructionDropper(), new KeptInstructionDecider()).Fold([], 0, Positions([]), null!, States));
    }

    private sealed class Folds : IStateTestReader, IStateSwitchChainFolder
    {
        public StateTest? Test { get; set; }

        public List<(string, int At, int Start)> Asked { get; } = [];

        public StateTest? Read(ImmutableArray<CilInstruction> instructions, int at, MoveNextRewrite rewrite, StateSet states, int start)
        {
            Assert.Same(States, states);
            Asked.Add(("test", at, start));
            return Test;
        }

        public StateFold Fold(ImmutableArray<CilInstruction> instructions, int index, int at, MoveNextRewrite rewrite, StateSet states, int start)
        {
            Assert.Same(States, states);
            Assert.Equal(0, index);
            Asked.Add(("chain", at, start));
            return StateFold.Kept;
        }
    }
}
