// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.ValueSets;
using NetWasm.Compiler.Analysis.ValueSets.BodyWalks;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.ValueSets.ValueFlowFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ValueSets.BodyWalks;

public sealed class NullAnsweringCallStepTests
{
    private static readonly FieldInstanceModel Found = Field(9, Node, "Found", Node, isStatic: true);
    private static readonly MethodInstanceModel Find = Method(40, "Find", Program, true, NoResult, Node);
    private static readonly MethodInstanceModel IsMissing = Method(41, "IsMissing", Program, true, Bool, Node, Int);
    private static readonly ManagedMethodBody Answers = Body(IsMissing, [], At(CilOperation.LoadArgument, 0), To(CilOperation.BranchIfFalse, 4),
        At(CilOperation.LoadArgument, 1), Op(CilOperation.Return), Number(1), Op(CilOperation.Return));

    // `if (!IsMissing(node, 0)) Found = node;`: only an object gets there.
    [Fact]
    public void TheArgumentIsNotNullWhereTheCallSaidSo() =>
        Assert.Equal("{1}", Stored(Answers, To(CilOperation.BranchIfTrue, 6)));

    // `if (IsMissing(node, 0) == false) Found = node;`
    [Fact]
    public void AComparedAnswerSaysAsMuch() =>
        Assert.Equal("{1}", Stored(Answers, Number(0), Op(CilOperation.CompareEqual), To(CilOperation.BranchIfFalse, 8)));

    // The other answer may come of an object too.
    [Fact]
    public void TheArgumentIsAnyValueWhereTheCallGaveNullsAnswer() =>
        Assert.Equal("{0-1}", Stored(Answers, To(CilOperation.BranchIfFalse, 6)));

    [Fact]
    public void ACallThatTellsNothingLeavesTheArgument() =>
        Assert.Equal("{0-1}", Stored(Body(IsMissing, [], At(CilOperation.LoadArgument, 1), Op(CilOperation.Return)), To(CilOperation.BranchIfTrue, 6)));

    // Another value stored in the argument's place since the call is not the one it was asked about.
    [Fact]
    public void AValueStoredSinceTheCallIsNotTheOneAskedAbout() =>
        Assert.Equal("{0}", Stored(Answers, Op(CilOperation.LoadNull), At(CilOperation.StoreArgument, 0), To(CilOperation.BranchIfTrue, 8)));

    [Fact]
    public void ACallTheInnerStepDoesNotFollowIsNotFollowed()
    {
        var step = new NullAnsweringCallStep(new Unfollowed(), new Calls(), new Answer(new(0, 1)));
        var walk = Walk();
        walk.Push(ValueSource.Object);
        walk.Push(ValueSource.Unfollowed);

        Assert.Equal([CilOperation.Call], step.Operations);
        Assert.False(step.Apply(With(CilOperation.Call, IsMissing), walk));
        Assert.Equal(2, walk.Height);
        // An operand that names no method is the inner step's to refuse.
        Assert.False(step.Apply(Op(CilOperation.Call), walk));
    }

    [Fact]
    public void TheInstructionAndTheWalkAreRequired()
    {
        var step = new NullAnsweringCallStep(new Unfollowed(), new Calls(), new Answer(null));
        Assert.Throws<ArgumentNullException>("instruction", () => step.Apply(null!, Walk()));
        Assert.Throws<ArgumentNullException>("walk", () => step.Apply(Op(CilOperation.Call), null!));
    }

    // What reaches the field where Find(node) asks IsMissing(node, 0), runs the code given and falls into the store.
    private static string Stored(ManagedMethodBody callee, params CilInstruction[] test)
    {
        var body = Body(Find, [], [At(CilOperation.LoadArgument, 0), Number(0), With(CilOperation.Call, IsMissing), .. test,
            At(CilOperation.LoadArgument, 0), With(CilOperation.StoreStaticField, Found), Op(CilOperation.Return)]);
        var summarizer = Summarizers().Create(Types(followsReferences: true),
            Lookups.Of(ImmutableDictionary<string, ManagedMethodBody>.Empty.Add(IsMissing.CanonicalName, callee)), new Sites([]), NoClasses, followsReferences: true);
        return Flow(body, summarizer, (ValueNodeKey.Parameter(Find, 0), new ValueSet(3, false)), (ValueNodeKey.Return(IsMissing), ValueSet.Booleans))
            .Values(NodeOf(Found)).ToString();
    }

    private static ValueWalk Walk()
    {
        var body = Body(Find, [], Op(CilOperation.Return));
        return new(body, new TrackedVariablesFactory(Types(), new Compiler.Analysis.ArgumentTypeReader(), TrackedVariables.Allowance).Create(body));
    }

    private sealed class Unfollowed : IValueFlowStep
    {
        public IReadOnlyList<CilOperation> Operations { get; } = [CilOperation.Call];

        public bool Apply(CilInstruction instruction, ValueWalk walk) => false;
    }

    private sealed class Answer(NullAnswer? answer) : INullAnswerReader
    {
        public NullAnswer? Read(MethodInstanceModel callee) => answer;
    }
}
