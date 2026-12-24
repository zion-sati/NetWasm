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

// The folds of a read of a state machine's cached state by the composed actors: once the rewrite knows the state (-1, or
// one of a set), the test consuming the read takes the same way every time, so it becomes a branch or nothing.
public sealed class StateReadFolderComposedTests
{
    private static StateReadFolder Folder() =>
        new(new StateTestReader(new StateComparisonDecider(new IntegerComparisonOperationDecider()), new KeptInstructionDecider()),
            new StateSwitchChainFolder(new InstructionDropper(), new KeptInstructionDecider()), new InstructionDropper(), new KeptInstructionDecider());

    private static (StateFold Fold, MoveNextRewrite Rewrite) FoldIn(ImmutableArray<CilInstruction> body, params int[] states)
    {
        var rewrite = new MoveNextRewrite(body.Length);
        return (Folder().Fold(body, 0, Positions(body), rewrite, new StateSet(states)), rewrite);
    }

    private static (bool Folded, MoveNextRewrite Rewrite) Fold(ImmutableArray<CilInstruction> body)
    {
        var (fold, rewrite) = FoldIn(body, -1);
        return (fold == StateFold.Folded, rewrite);
    }

    // The state is -1: brfalse falls through, brtrue branches, a pop just drops it.
    [Theory]
    [InlineData(CilOperation.BranchIfFalse, false)]
    [InlineData(CilOperation.BranchIfTrue, true)]
    public void ATruthTestOfTheStateFoldsToItsOutcome(CilOperation test, bool taken)
    {
        var (folded, rewrite) = Fold(Read((test, To(5))));

        Assert.True(folded);
        Assert.True(rewrite.Removed[0] && rewrite.Removed[1]);
        Assert.Equal(taken ? To(5) : null, Branched(rewrite));
    }

    [Fact]
    public void APopOfTheStateFoldsToNothing()
    {
        var (folded, rewrite) = Fold(Read((CilOperation.Pop, None)));

        Assert.True(folded);
        Assert.Null(Branched(rewrite));
    }

    // A state popped unread decides nothing, whichever state it is.
    [Fact]
    public void APoppedStateFolds() => Assert.Equal(StateFold.Folded, FoldIn(Read((CilOperation.Pop, None)), 0, 1).Fold);

    // Each comparison with a constant, signed and unsigned, on -1 (0xFFFFFFFF unsigned).
    [Theory]
    [InlineData(CilOperation.BranchIfEqual, -1, true)]
    [InlineData(CilOperation.BranchIfNotEqual, -1, false)]
    [InlineData(CilOperation.BranchIfGreaterThanSigned, -2, true)]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualSigned, 0, false)]
    [InlineData(CilOperation.BranchIfLessThanSigned, 0, true)]
    [InlineData(CilOperation.BranchIfLessThanOrEqualSigned, -2, false)]
    [InlineData(CilOperation.BranchIfGreaterThanUnsigned, 5, true)]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualUnsigned, -1, true)]
    [InlineData(CilOperation.BranchIfLessThanUnsigned, 5, false)]
    [InlineData(CilOperation.BranchIfLessThanOrEqualUnsigned, 1, false)]
    public void AComparisonOfTheStateWithAConstantFoldsToItsOutcome(CilOperation test, int constant, bool taken)
    {
        var (folded, rewrite) = Fold(Read((CilOperation.LoadInt32, Constant(constant)), (test, To(6))));

        Assert.True(folded);
        Assert.True(rewrite.Removed[1] && rewrite.Removed[2]);
        Assert.Equal(taken ? To(6) : null, Branched(rewrite));
    }

    // `ldc.i4 k; pop; pop`: a test the decoder emptied, which takes no branch.
    [Fact]
    public void AnEmptiedTestFoldsToNothing()
    {
        var (folded, rewrite) = Fold(Read((CilOperation.LoadInt32, Constant(3)), (CilOperation.Pop, None), (CilOperation.Pop, None)));

        Assert.True(folded);
        Assert.True(rewrite.Removed[3]);
        Assert.Null(Branched(rewrite));
    }

    // A consumer the fold does not know, a shift with nothing after it, a read at the end, and a branch to an offset the
    // body does not have: none folds.
    [Fact]
    public void AnUnknownOrIncompleteTestDoesNotFold()
    {
        Assert.False(Fold(Read((CilOperation.Add, None))).Folded);
        Assert.False(Fold(Read((CilOperation.LoadInt32, Constant(1)), (CilOperation.Add, None))).Folded);
        Assert.False(Fold(Code((CilOperation.LoadLocal, Slot(0)))).Folded);
        Assert.False(Fold(Code((CilOperation.LoadLocal, Slot(0)), (CilOperation.LoadInt32, Constant(1)),
            (CilOperation.Subtract, None))).Folded);
        Assert.False(Fold(Read((CilOperation.BranchIfTrue, To(99)))).Folded);
    }

    [Fact]
    public void ASwitchChainOnTheStateGoesWithABranchToTheCaseItTakes()
    {
        // -1 matches the second case; the chain and its pop go.
        var body = Read(Chain(1, (0, 12), (-1, 13)));
        var (folded, rewrite) = Fold(body);
        Assert.True(folded);
        Assert.True(rewrite.Removed[11]);
        Assert.Equal(To(13), Branched(rewrite));

        // Shifted by -3, -1 is 2, which no case names: the chain goes with no branch.
        var (shifted, unmatched) = Fold(Read([(CilOperation.LoadInt32, Constant(-3)), (CilOperation.Subtract, None), .. Chain(3, (0, 9))]));
        Assert.True(shifted);
        Assert.Null(Branched(unmatched));
    }

    [Fact]
    public void AMalformedSwitchChainDoesNotFold()
    {
        // A link that branches past its successor, and a chain without its final pop.
        Assert.False(Fold(Read((CilOperation.Duplicate, None), (CilOperation.LoadInt32, Constant(0)),
            (CilOperation.BranchIfNotEqual, To(9)), (CilOperation.Pop, None), (CilOperation.Branch, To(9)), (CilOperation.Pop, None))).Folded);
        Assert.False(Fold(Read((CilOperation.Duplicate, None), (CilOperation.LoadInt32, Constant(0)),
            (CilOperation.BranchIfNotEqual, To(6)), (CilOperation.Pop, None), (CilOperation.Branch, To(9)), (CilOperation.Add, None))).Folded);
    }

    // With a set of states, a test folds when every state takes it the same way and stays when they differ.
    [Fact]
    public void ATruthTestOfAStateSetFoldsOnlyWhenEveryStateAgrees()
    {
        Assert.Equal(StateFold.Folded, FoldIn(Read((CilOperation.BranchIfFalse, To(5))), 1, 2).Fold);
        var (fold, rewrite) = FoldIn(Read((CilOperation.BranchIfFalse, To(5))), 0);
        Assert.Equal(StateFold.Folded, fold);
        Assert.Equal(To(5), Branched(rewrite));
        Assert.Equal(StateFold.Kept, FoldIn(Read((CilOperation.BranchIfTrue, To(5))), 0, 1).Fold);
        Assert.Equal(StateFold.Folded, FoldIn(Read((CilOperation.Pop, None)), 0, 1).Fold);
    }

    // An ordered comparison decides by the set's least and greatest states (in the comparison's order).
    [Theory]
    [InlineData(CilOperation.BranchIfGreaterThanSigned, 5, true)]
    [InlineData(CilOperation.BranchIfLessThanOrEqualSigned, 2, true)]
    [InlineData(CilOperation.BranchIfLessThanOrEqualSigned, 0, false)]
    [InlineData(CilOperation.BranchIfGreaterThanUnsigned, 0, false)]
    [InlineData(CilOperation.BranchIfLessThanOrEqualUnsigned, -1, true)]
    [InlineData(CilOperation.BranchIfLessThanUnsigned, -1, false)]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualSigned, -1, true)]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualUnsigned, 0, true)]
    [InlineData(CilOperation.BranchIfLessThanSigned, 3, true)]
    [InlineData(CilOperation.BranchIfEqual, 2, false)]
    [InlineData(CilOperation.BranchIfNotEqual, 7, true)]
    public void AComparisonOfAStateSetFoldsOnlyWhenEveryStateAgrees(CilOperation test, int constant, bool folds)
    {
        // States -1, 0 and 2: unsigned, -1 orders above both others.
        Assert.Equal(folds ? StateFold.Folded : StateFold.Kept, FoldIn(Read((CilOperation.LoadInt32, Constant(constant)), (test, To(6))), -1, 0, 2).Fold);
    }

    // After `ldc.i4 k`, only a two-operand branch compares the state with k: a comparison that pushes its result, or a
    // branch on k alone, is no test of the state.
    [Theory]
    [InlineData(CilOperation.CompareGreaterThanSigned)]
    [InlineData(CilOperation.BranchIfTrue)]
    public void AConstantTestedByNoTwoOperandBranchIsUnmatched(CilOperation test) =>
        Assert.Equal(StateFold.Unmatched, FoldIn(Read((CilOperation.LoadInt32, Constant(1)),
            (test, test == CilOperation.BranchIfTrue ? To(6) : None)), -1, 0, 2).Fold);

    // Shifted by `ldc.i4 k; sub`, an unsigned comparison orders the states from k up below the ones under k.
    [Fact]
    public void AnUnsignedComparisonOfAShiftedStateSetOrdersTheStatesFromTheShiftFirst()
    {
        // States 1 and 2 less 1 are 0 and 1, both below 2 unsigned: taken.
        var (fold, rewrite) = FoldIn(Read((CilOperation.LoadInt32, Constant(1)), (CilOperation.Subtract, None),
            (CilOperation.LoadInt32, Constant(2)), (CilOperation.BranchIfLessThanUnsigned, To(8))), 1, 2);
        Assert.Equal(StateFold.Folded, fold);
        Assert.Equal(To(8), Branched(rewrite));
        // State 0 less 1 is 0xFFFFFFFF, above every small bound: states 0 and 2 disagree.
        Assert.Equal(StateFold.Kept, FoldIn(Read((CilOperation.LoadInt32, Constant(1)), (CilOperation.Subtract, None),
            (CilOperation.LoadInt32, Constant(5)), (CilOperation.BranchIfLessThanUnsigned, To(8))), 0, 2).Fold);
        // Every state below the shift: the greatest unsigned value is the largest of them less the shift.
        Assert.Equal(StateFold.Folded, FoldIn(Read((CilOperation.LoadInt32, Constant(5)), (CilOperation.Subtract, None),
            (CilOperation.LoadInt32, Constant(3)), (CilOperation.BranchIfGreaterThanUnsigned, To(8))), 0, 1).Fold);
    }

    // A shift that could wrap a state past int's range keeps the test.
    [Fact]
    public void AShiftThatCouldWrapKeepsTheComparison()
    {
        Assert.Equal(StateFold.Kept, FoldIn(Read((CilOperation.LoadInt32, Constant(-10)), (CilOperation.Subtract, None),
            (CilOperation.LoadInt32, Constant(0)), (CilOperation.BranchIfGreaterThanSigned, To(8))), int.MaxValue).Fold);
        Assert.Equal(StateFold.Kept, FoldIn(Read((CilOperation.LoadInt32, Constant(10)), (CilOperation.Subtract, None),
            (CilOperation.LoadInt32, Constant(0)), (CilOperation.BranchIfGreaterThanSigned, To(8))), int.MinValue).Fold);
    }

    [Fact]
    public void AnEmptiedOrUnknownTestOfAStateSetFoldsOrIsUnmatched()
    {
        var (fold, rewrite) = FoldIn(Read((CilOperation.LoadInt32, Constant(3)), (CilOperation.Pop, None), (CilOperation.Pop, None)), 0, 1);
        Assert.Equal(StateFold.Folded, fold);
        Assert.True(rewrite.Removed[3]);
        Assert.Equal(StateFold.Unmatched, FoldIn(Read((CilOperation.LoadInt32, Constant(3)), (CilOperation.Add, None)), 0).Fold);
        Assert.Equal(StateFold.Unmatched, FoldIn(Read((CilOperation.Add, None)), 0).Fold);
        Assert.Equal(StateFold.Unmatched, FoldIn(Code((CilOperation.LoadLocal, Slot(0))), 0).Fold);
        Assert.Equal(StateFold.Unmatched, FoldIn(Code((CilOperation.LoadLocal, Slot(0)),
            (CilOperation.LoadInt32, Constant(1)), (CilOperation.Subtract, None)), 0).Fold);
        Assert.Equal(StateFold.Unmatched, FoldIn(Read((CilOperation.BranchIfFalse, To(99))), 0).Fold);
    }

    // The chain on a state set: one state's case becomes a branch; with several, the cases no state takes go.
    [Fact]
    public void ASwitchChainOnAStateSetKeepsOnlyTheCasesItsStatesTake()
    {
        var (single, branched) = FoldIn(Read(Chain(1, (0, 12), (1, 13))), 1);
        Assert.Equal(StateFold.Folded, single);
        Assert.Equal(To(13), Branched(branched));

        Assert.Equal(StateFold.Folded, FoldIn(Read(Chain(1, (0, 12), (1, 13))), 5).Fold);

        // States 0 and 2: the case for 1, and a second case for 0 that the first shadows, go.
        var (kept, rewrite) = FoldIn(Read(Chain(1, (0, 17), (1, 18), (0, 19), (2, 19))), 0, 2);
        Assert.Equal(StateFold.Kept, kept);
        Assert.False(rewrite.Removed[1]);
        Assert.True(rewrite.Removed[6] && rewrite.Removed[10]);
        Assert.True(rewrite.Removed[11] && rewrite.Removed[15]);
        Assert.False(rewrite.Removed[16]);

        Assert.Equal(StateFold.Unmatched, FoldIn(Read((CilOperation.Duplicate, None), (CilOperation.LoadInt32, Constant(0)),
            (CilOperation.BranchIfNotEqual, To(9)), (CilOperation.Pop, None), (CilOperation.Branch, To(9)), (CilOperation.Pop, None)), 0).Fold);
        Assert.Equal(StateFold.Unmatched, FoldIn(Read((CilOperation.Duplicate, None), (CilOperation.Add, None)), 0).Fold);
    }

    // A chain on a state set ends with its pop: a dup with no room for a link after it, a chain whose pop an earlier fold
    // removed, or one that ends with something else, is not a chain.
    [Fact]
    public void AChainWithoutItsPopOnAStateSetIsUnmatched()
    {
        Assert.Equal(StateFold.Unmatched, FoldIn(Code((CilOperation.LoadLocal, Slot(0)), (CilOperation.Duplicate, None),
            (CilOperation.Pop, None), (CilOperation.Return, None)), 0).Fold);

        var chain = Read(Chain(1, (0, 12)));
        var removed = new MoveNextRewrite(chain.Length);
        removed.Removed[6] = true;
        Assert.Equal(StateFold.Unmatched, Folder().Fold(chain, 0, Positions(chain), removed, new StateSet([0])));

        Assert.Equal(StateFold.Unmatched, FoldIn(Read([.. Chain(1, (0, 12))[..5], (CilOperation.Add, None)]), 0).Fold);
    }

    // Each way a chain's link can differ from the decoder's: no constant, another test, a test that does not branch to
    // the next link, no pop, no branch to the case, and a link that ends the body.
    public static TheoryData<int> Malformations => [0, 1, 2, 3, 4, 5];

    private static ImmutableArray<CilInstruction> Malformed(int malformation)
    {
        (CilOperation, CilOperand)[] link =
        [
            (CilOperation.Duplicate, None),
            malformation == 0 ? (CilOperation.LoadLocal, Slot(1)) : (CilOperation.LoadInt32, Constant(0)),
            malformation == 1 ? (CilOperation.BranchIfEqual, To(6)) : (CilOperation.BranchIfNotEqual, To(malformation == 2 ? 7 : 6)),
            malformation == 3 ? (CilOperation.Nop, None) : (CilOperation.Pop, None),
            malformation == 4 ? (CilOperation.Nop, None) : (CilOperation.Branch, To(8)),
        ];
        return malformation == 5
            ? Code([(CilOperation.LoadLocal, Slot(0)), .. link])
            : Read([.. link, (CilOperation.Pop, None)]);
    }

    [Theory]
    [MemberData(nameof(Malformations))]
    public void AChainWithAMalformedLinkIsNotFolded(int malformation)
    {
        var body = Malformed(malformation);

        Assert.False(Fold(body).Folded);
        Assert.Equal(StateFold.Unmatched, FoldIn(body, 0).Fold);
    }
}
