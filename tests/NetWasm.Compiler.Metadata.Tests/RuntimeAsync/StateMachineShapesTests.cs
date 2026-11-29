// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using static NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachineShapes;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync;

// The folds of a read of a state machine's cached state: once the rewrite knows the state (-1, or one of a set), the
// test consuming the read takes the same way every time, so it becomes a branch or nothing. Instruction i is at offset
// i here, so a branch target names the instruction it reaches.
public sealed class StateMachineShapesTests
{
    private static readonly CilOperand None = new CilOperand.None();

    private static CilOperand.BranchTarget To(int index) => new(index);

    private static CilOperand.ConstantI4 Constant(int value) => new(value);

    private static ImmutableArray<CilInstruction> Body(params (CilOperation Operation, CilOperand Operand)[] instructions) =>
        [.. instructions.Select(static (instruction, index) => new CilInstruction(index, index + 1, instruction.Operation, instruction.Operand))];

    private static Dictionary<int, int> Positions(ImmutableArray<CilInstruction> body) =>
        body.Select(static (instruction, index) => (instruction.Offset, index)).ToDictionary();

    // The state read at 0, its test from 1, and targets at the end.
    private static ImmutableArray<CilInstruction> Read(params (CilOperation Operation, CilOperand Operand)[] test) =>
        Body([(CilOperation.LoadLocal, new CilOperand.Index(0)), .. test,
            (CilOperation.Nop, None), (CilOperation.Nop, None), (CilOperation.Nop, None), (CilOperation.Return, None)]);

    private static (bool Folded, Rewriting Rewrite) Fold(ImmutableArray<CilInstruction> body)
    {
        var rewrite = new Rewriting(body.Length);
        return (FoldState(body, 0, Positions(body), rewrite), rewrite);
    }

    private static CilOperand? Branched(Rewriting rewrite) =>
        rewrite.Replaced.TryGetValue(0, out var elements)
            ? Assert.IsType<CilBodyElement.Instruction>(Assert.Single(elements)).Operand
            : null;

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

    // -1 is past any switch table, so the switch falls through; less a constant (`ldc.i4 k; sub`) it can land inside.
    [Fact]
    public void ASwitchOnTheStateTakesTheCaseItsShiftedValueNames()
    {
        Assert.Null(Branched(Fold(Read((CilOperation.Switch, new CilOperand.SwitchTargets([5, 6])))).Rewrite));
        // -1 - (-2) = 1: the second case.
        var (folded, rewrite) = Fold(Read((CilOperation.LoadInt32, Constant(-2)), (CilOperation.Subtract, None),
            (CilOperation.Switch, new CilOperand.SwitchTargets([6, 7]))));
        Assert.True(folded);
        Assert.Equal(To(7), Branched(rewrite));
    }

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
        Assert.False(Fold(Body((CilOperation.LoadLocal, new CilOperand.Index(0)))).Folded);
        Assert.False(Fold(Body((CilOperation.LoadLocal, new CilOperand.Index(0)), (CilOperation.LoadInt32, Constant(1)),
            (CilOperation.Subtract, None))).Folded);
        Assert.False(Fold(Read((CilOperation.BranchIfTrue, To(99)))).Folded);
    }

    // The decoder's switch chain: `dup; ldc.i4 c; bne.un next; pop; br case` per case, then `pop`.
    private static (CilOperation, CilOperand)[] Chain(int first, params (int Constant, int Case)[] cases)
    {
        var links = new List<(CilOperation, CilOperand)>();
        var at = first;
        foreach (var (constant, target) in cases)
        {
            links.AddRange([(CilOperation.Duplicate, None), (CilOperation.LoadInt32, Constant(constant)),
                (CilOperation.BranchIfNotEqual, To(at + 5)), (CilOperation.Pop, None), (CilOperation.Branch, To(target))]);
            at += 5;
        }
        links.Add((CilOperation.Pop, None));
        return [.. links];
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

    private static (StateFold Fold, Rewriting Rewrite) FoldIn(ImmutableArray<CilInstruction> body, params int[] states)
    {
        var rewrite = new Rewriting(body.Length);
        return (FoldStates(body, 0, Positions(body), rewrite, new StateSet(states)), rewrite);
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

    [Fact]
    public void ASwitchOnAStateSetFoldsWhenEveryStateTakesOneCaseOrNone()
    {
        var table = new CilOperand.SwitchTargets([5, 6, 5]);
        Assert.Equal(StateFold.Folded, FoldIn(Read((CilOperation.Switch, table)), 7, 8).Fold);
        var (fold, rewrite) = FoldIn(Read((CilOperation.Switch, table)), 0, 2);
        Assert.Equal(StateFold.Folded, fold);
        Assert.Equal(To(5), Branched(rewrite));
        Assert.Equal(StateFold.Kept, FoldIn(Read((CilOperation.Switch, table)), 0, 1).Fold);
        // One state in the table, one past it: some take a case and some fall through.
        Assert.Equal(StateFold.Kept, FoldIn(Read((CilOperation.Switch, table)), 0, 9).Fold);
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
        Assert.Equal(StateFold.Unmatched, FoldIn(Body((CilOperation.LoadLocal, new CilOperand.Index(0))), 0).Fold);
        Assert.Equal(StateFold.Unmatched, FoldIn(Body((CilOperation.LoadLocal, new CilOperand.Index(0)),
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
        Assert.Equal(StateFold.Unmatched, FoldIn(Body((CilOperation.LoadLocal, new CilOperand.Index(0)), (CilOperation.Duplicate, None),
            (CilOperation.Pop, None), (CilOperation.Return, None)), 0).Fold);

        var chain = Read(Chain(1, (0, 12)));
        var removed = new Rewriting(chain.Length);
        removed.Removed[6] = true;
        Assert.Equal(StateFold.Unmatched, FoldStates(chain, 0, Positions(chain), removed, new StateSet([0])));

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
            malformation == 0 ? (CilOperation.LoadLocal, new CilOperand.Index(1)) : (CilOperation.LoadInt32, Constant(0)),
            malformation == 1 ? (CilOperation.BranchIfEqual, To(6)) : (CilOperation.BranchIfNotEqual, To(malformation == 2 ? 7 : 6)),
            malformation == 3 ? (CilOperation.Nop, None) : (CilOperation.Pop, None),
            malformation == 4 ? (CilOperation.Nop, None) : (CilOperation.Branch, To(8)),
        ];
        return malformation == 5
            ? Body([(CilOperation.LoadLocal, new CilOperand.Index(0)), .. link])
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

    private static readonly MethodDefinitionModel Method = new(new(new AssemblyIdentity("shapes"), 0x06000001),
        new(new AssemblyIdentity("shapes"), 0x02000002), "M", true, new MethodSignatureModel(CliValueKind.Void, []), 1);

    private static CilMethodBody MethodBody(params (CilOperation Operation, CilOperand Operand)[] instructions) =>
        new(Method, 8, [], Body(instructions));

    private static int[]? Producers(CilMethodBody body) =>
        StateMachineShapes.Producers(body, CilStackDepths.Compute(body)!);

    // Paths that join with the same value keep its producer; with different values, the slot's producer is unknown.
    [Fact]
    public void AJoinKeepsAProducerBothPathsShare()
    {
        var shared = Producers(MethodBody((CilOperation.LoadArgument, new CilOperand.Index(0)), (CilOperation.Duplicate, None),
            (CilOperation.BranchIfTrue, To(4)), (CilOperation.Nop, None), (CilOperation.Pop, None), (CilOperation.Return, None)))!;
        // dup pushes both copies, so the slot both paths keep is the dup's.
        Assert.Equal(1, shared[4]);

        var differing = Producers(MethodBody((CilOperation.LoadArgument, new CilOperand.Index(0)), (CilOperation.BranchIfTrue, To(4)),
            (CilOperation.LoadInt32, Constant(1)), (CilOperation.Branch, To(5)), (CilOperation.LoadInt32, Constant(2)),
            (CilOperation.Pop, None), (CilOperation.Return, None)))!;
        Assert.Equal(-1, differing[5]);

        // A switch sends its stack to each case.
        var switched = Producers(MethodBody((CilOperation.LoadArgument, new CilOperand.Index(0)), (CilOperation.LoadInt32, Constant(0)),
            (CilOperation.Switch, new CilOperand.SwitchTargets([4, 5])), (CilOperation.Nop, None), (CilOperation.Nop, None),
            (CilOperation.Pop, None), (CilOperation.Return, None)))!;
        Assert.Equal(0, switched[5]);
    }

    // A filter and its handler start with the exception, which no instruction pushed; a finally with nothing.
    [Fact]
    public void HandlersStartWithAnExceptionNoInstructionPushed()
    {
        var body = MethodBody((CilOperation.Nop, None), (CilOperation.Leave, To(8)), (CilOperation.Pop, None),
            (CilOperation.LoadInt32, Constant(1)), (CilOperation.EndFilter, None), (CilOperation.Pop, None),
            (CilOperation.Rethrow, None), (CilOperation.EndFinally, None), (CilOperation.Return, None)) with
        {
            ExceptionRegions =
            [
                new(CilExceptionRegionKind.Filter, 0, 2, 5, 2, null, 2),
                new(CilExceptionRegionKind.Finally, 0, 2, 7, 1, null, null),
            ],
        };

        var producers = Producers(body)!;

        Assert.Equal(-1, producers[2]);
        Assert.Equal(-1, producers[5]);
    }

    // A branch back that carries a value has no answer; one with an empty stack reaches a body whose values are unknown.
    [Fact]
    public void ABranchBackCarryingAValueHasNoProducers()
    {
        // The depths say what the body would carry (CilStackDepths itself gives up on such a body).
        Assert.Null(StateMachineShapes.Producers(MethodBody((CilOperation.LoadInt32, Constant(1)), (CilOperation.Branch, To(0))),
            new Dictionary<int, int> { [0] = 0, [1] = 1 }));

        var loop = Producers(MethodBody((CilOperation.Branch, To(3)), (CilOperation.Nop, None), (CilOperation.Return, None),
            (CilOperation.Branch, To(1))))!;
        Assert.Equal([-1, -1, -1, -1], loop);

        // A loop body only a branch back reaches, with a value on the stack there.
        Assert.Null(StateMachineShapes.Producers(MethodBody((CilOperation.Branch, To(3)), (CilOperation.Pop, None),
            (CilOperation.Return, None), (CilOperation.LoadInt32, Constant(1)), (CilOperation.Branch, To(1))),
            new Dictionary<int, int> { [0] = 0, [1] = 1, [2] = 0, [3] = 0, [4] = 1 }));
    }

    // An instruction nothing reaches has no producers; a depth that pops past what the body pushed has no answer.
    [Fact]
    public void AnUnreachedInstructionOrAnInconsistentDepthHasNoProducers()
    {
        var unreached = MethodBody((CilOperation.Return, None), (CilOperation.Pop, None));
        Assert.Equal(-1, StateMachineShapes.Producers(unreached, new Dictionary<int, int> { [0] = 0 })![1]);

        var inconsistent = MethodBody((CilOperation.Pop, None), (CilOperation.Return, None));
        Assert.Null(StateMachineShapes.Producers(inconsistent, new Dictionary<int, int> { [0] = 1, [1] = 0 }));
    }

    [Fact]
    public void ADefinitionNameIsAGenericInstantiationsDefinitionOrTheTypeItself()
    {
        var definition = CliTypeIdentity.Named(new AssemblyIdentity("shapes"), "System.Threading.Tasks", "Task`1", false);
        var instance = CliTypeIdentity.GenericInstantiation(definition, [CliTypeIdentity.FromStackKind(CliValueKind.I4)]);

        Assert.Equal("System.Threading.Tasks.Task`1", DefinitionName(instance));
        Assert.Equal("System.Threading.Tasks.Task`1", DefinitionName(definition));
    }

    [Fact]
    public void AStateSetIsSortedAndNeverEmpty()
    {
        var states = new StateSet([5, -1, 2, 5]);

        Assert.Equal((3, -1, 5), (states.Count, states.Min, states.Max));
        Assert.Equal([-1, 2, 5], Enumerable.Range(0, states.Count).Select(position => states[position]));
        Assert.Equal((1, 2, 3), (states.FirstAtLeast(0), states.FirstAtLeast(5), states.FirstAtLeast(6)));
        Assert.Throws<ArgumentException>(() => new StateSet([]));
    }

    // A fold's branch, written against MoveNext's offsets, branches to the label of the instruction it named; a local
    // instruction names the draft's local; anything else stays as it is.
    [Fact]
    public void AReplacementIsWrittenInTheDraftsTerms()
    {
        var label = new CilBodyLabel();
        var local = new CilBodyLocal(CliTypeIdentity.Primitive("int", CliValueKind.I4));
        var labels = ImmutableDictionary<int, CilBodyLabel>.Empty.Add(3, label);

        Assert.Equal(new CilBodyElement.Branch(CilOperation.Branch, label),
            Labeled(new CilBodyElement.Instruction(CilOperation.Branch, To(3)), [local], labels));
        Assert.Equal(new CilBodyElement.LocalInstruction(CilOperation.StoreLocal, local),
            Labeled(new CilBodyElement.Instruction(CilOperation.StoreLocal, new CilOperand.Index(0)), [local], labels));
        var pop = new CilBodyElement.Instruction(CilOperation.Pop, None);
        Assert.Same(pop, Labeled(pop, [local], labels));
    }

    // What a switch reaches is reached, each case's target and the instruction after it.
    [Fact]
    public void ASwitchReachesEachOfItsTargets()
    {
        var (first, second, never) = (new CilBodyLabel(), new CilBodyLabel(), new CilBodyLabel());
        var returns = Enumerable.Range(0, 4).Select(_ => new CilBodyElement.Instruction(CilOperation.Return, None)).ToArray();
        List<CilBodyElement> elements =
        [
            new CilBodyElement.Switch([first, second]),
            returns[0],
            new CilBodyElement.Mark(first),
            returns[1],
            new CilBodyElement.Mark(second),
            returns[2],
            new CilBodyElement.Mark(never),
            returns[3],
        ];

        var reached = Reachable(elements, []).ToArray();

        // The returns are equal records, so each is found by reference.
        Assert.Equal([true, true, true, false], returns.Select(element => reached.Any(item => ReferenceEquals(item, element))));
        Assert.Equal(3, reached.OfType<CilBodyElement.Mark>().Count());
    }
}
