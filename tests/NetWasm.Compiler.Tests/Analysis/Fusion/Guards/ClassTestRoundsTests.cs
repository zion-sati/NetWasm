// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Analysis.Fusion.Guards;
using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion.Guards;

using static ObjectReplacementFixtures;

public sealed class ClassTestRoundsTests
{
    private static readonly IControlFlowGraphBuilder Graphs = new ControlFlowGraphBuilderFactory().Create();
    private static readonly MethodInstanceModel Root = Method(0x100, "Run", isStatic: true, Pair);
    private static readonly MethodInstanceModel Own = Method(5, "GetEnumerator", isStatic: true, Pair);
    private static readonly ReceiverDependentCallClassifier DependentCalls = new();
    private readonly Rounds _rounds = new();
    private readonly Calls _calls = new();
    private readonly Counter _counter = new();
    private readonly ClassTestChoices _choices = new();

    private static CilMethodBody Code(int maximumStack, params MethodInstanceModel[] called)
    {
        var code = new CilBuilder();
        for (var call = 0; call < 100; call++) code.Op(CilOperation.Nop);
        foreach (var method in called) code.Op(CilOperation.Call, new CilOperand.MethodInstance(method));
        return Body(code.Return()) with { MethodInstance = Root, MaxStack = maximumStack };
    }

    private ClassTestRounds Tested() => new(_rounds, _calls, _choices, DependentCalls, new Tests(), _counter, Graphs, ValidatedStacks.Create());

    private CilMethodBody Inline() => Tested().Inline(new(Root, ValidatedStacks.Create().Validate(Graphs.Build(Code(1)))));

    // The first call whose object is gone gets the test, and no other is tried then.
    [Fact]
    public void TheTestStaysWhereTheClassesObjectIsGone()
    {
        _calls.Count = 3;
        _rounds.Results = [Code(10), Code(11, Own), Code(12, Method(6, "Other", isStatic: true, Pair)), Code(13)];

        Assert.Equal(12, Inline().MaxStack);
        Assert.Equal([1, 100, 101], _rounds.Asked);
    }

    // The class's method still makes its object: it is called, or its code is there and the object with it.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ATestThatLeavesTheObjectGoes(bool isCalled)
    {
        _calls.Count = 1;
        _rounds.Results = [Code(10), isCalled ? Code(11, Own) : Code(11)];
        if (!isCalled) _counter.Made[11] = ["Enumerator"];

        Assert.Equal(10, Inline().MaxStack);
    }

    // An object the method made before the test is not the class's.
    [Fact]
    public void AnObjectOfTheMethodsOwnMayStay()
    {
        _calls.Count = 1;
        _rounds.Results = [Code(10), Code(11)];
        _counter.Made[10] = ["Kept", "Gone"];
        _counter.Made[11] = ["Kept"];

        Assert.Equal(11, Inline().MaxStack);
    }

    // Each try is a compile of the method.
    [Fact]
    public void AMethodWithManyCallsIsTriedAFewTimes()
    {
        _calls.Count = 100;
        _rounds.Results = [Code(10), .. Enumerable.Repeat(Code(11, Own), 100)];

        Assert.Equal(10, Inline().MaxStack);
        Assert.Equal(1 + ClassTestRounds.MaximumTries, _rounds.Asked.Count);
    }

    // The fifth to the seventh of these are in a loop: a branch goes back to the fifth from the seventh.
    [Fact]
    public void ACallInALoopIsTriedFirst()
    {
        _calls.Count = 7;
        var body = Code(10);
        var back = body.Instructions[6] with { Operation = CilOperation.Branch, Operand = new CilOperand.BranchTarget(body.Instructions[4].Offset) };
        _rounds.Results = [body with { Instructions = body.Instructions.SetItem(6, back) }, .. Enumerable.Repeat(Code(11, Own), 4)];

        Assert.Equal(10, Inline().MaxStack);
        Assert.Equal([1, 104, 105, 106, 100], _rounds.Asked);
    }

    // The method's own call may still turn out to run one method, which needs no test. One that inlined code brought is not asked
    // about again.
    [Fact]
    public void TheMethodsOwnCallWaitsUntilItIsChosen()
    {
        _calls.Count = 2;
        var body = Code(10);
        body = body with { Instructions = body.Instructions.SetItem(1, body.Instructions[1] with { CallSite = 8 }) };
        _rounds.Results = [body, Code(11, Own), body, Code(11, Own), Code(12)];

        Assert.Equal(10, Inline().MaxStack);
        Assert.Equal([1, 100], _rounds.Asked);

        Assert.True(_choices.Choose(Root.CanonicalName, 8));
        Assert.Equal(12, Inline().MaxStack);
        Assert.Equal([1, 100, 1, 100, 101], _rounds.Asked);
    }

    [Fact]
    public void EachOfTheMethodsOwnCallsWaits()
    {
        _calls.Count = 2;
        var body = Code(10);
        body = body with
        {
            Instructions = body.Instructions.SetItem(0, body.Instructions[0] with { CallSite = 8 }).SetItem(1, body.Instructions[1] with { CallSite = 9 }),
        };
        _rounds.Results = [body];

        Assert.Same(body, Inline());
        Assert.True(_choices.Choose(Root.CanonicalName, 8));
        Assert.True(_choices.Choose(Root.CanonicalName, 9));
    }

    // No later optimization could test it, so it gets the test now.
    [Theory]
    [InlineData(-3, true, false, true)]
    [InlineData(0, true, false, true)]
    [InlineData(9, true, false, false)]
    [InlineData(-3, true, true, false)]
    [InlineData(-3, false, false, false)]
    public void TheMethodsOwnCallDoesNotWaitBesideOneAnInlinedBodyBrought(long key, bool isVirtual, bool isFinal, bool isTested)
    {
        _calls.Count = 1;
        var brought = Method(6, "MoveNext", isStatic: false, Pair);
        brought = brought with { Definition = brought.Definition with { IsVirtual = isVirtual, IsFinal = isFinal } };
        var body = Code(10);
        body = body with
        {
            Instructions = body.Instructions.SetItem(0, body.Instructions[0] with { CallSite = 8 })
                .SetItem(5, body.Instructions[5] with { Operation = CilOperation.CallVirtual, Operand = new CilOperand.MethodInstance(brought), CallSite = key }),
        };
        _rounds.Results = [body, Code(12)];

        Assert.Equal(isTested ? 12 : 10, Inline().MaxStack);
    }

    // The call for the other classes keeps the key, also where an inlined body brought it.
    [Theory]
    [InlineData(8)]
    [InlineData(-8)]
    public void ACallThatHasItsTestGetsNoSecond(long key)
    {
        _calls.Count = 2;
        _choices.Record(Root.CanonicalName, key);
        _choices.Choose(Root.CanonicalName, key);
        var body = Code(10);
        body = body with
        {
            Instructions = body.Instructions.SetItem(1, body.Instructions[1] with { CallSite = key })
                .SetItem(5, body.Instructions[5] with { Operation = CilOperation.GetObjectType, CallSite = key }),
        };
        _rounds.Results = [body, Code(12)];

        Assert.Equal(12, Inline().MaxStack);
        Assert.Equal([1, 100], _rounds.Asked);
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var stacks = ValidatedStacks.Create();
        Assert.Throws<ArgumentNullException>(() => new ClassTestRounds(null!, _calls, _choices, DependentCalls, new Tests(), _counter, Graphs, stacks));
        Assert.Throws<ArgumentNullException>(() => new ClassTestRounds(_rounds, null!, _choices, DependentCalls, new Tests(), _counter, Graphs, stacks));
        Assert.Throws<ArgumentNullException>(() => new ClassTestRounds(_rounds, _calls, null!, DependentCalls, new Tests(), _counter, Graphs, stacks));
        Assert.Throws<ArgumentNullException>(() => new ClassTestRounds(_rounds, _calls, _choices, null!, new Tests(), _counter, Graphs, stacks));
        Assert.Throws<ArgumentNullException>(() => new ClassTestRounds(_rounds, _calls, _choices, DependentCalls, null!, _counter, Graphs, stacks));
        Assert.Throws<ArgumentNullException>(() => new ClassTestRounds(_rounds, _calls, _choices, DependentCalls, new Tests(), null!, Graphs, stacks));
        Assert.Throws<ArgumentNullException>(() => new ClassTestRounds(_rounds, _calls, _choices, DependentCalls, new Tests(), _counter, null!, stacks));
        Assert.Throws<ArgumentNullException>(() => new ClassTestRounds(_rounds, _calls, _choices, DependentCalls, new Tests(), _counter, Graphs, null!));
        Assert.Throws<ArgumentNullException>(() => Tested().Inline(null!));
    }

    // Bodies are told apart by their stack sizes.
    private sealed class Rounds : IInliningRounds
    {
        internal CilMethodBody[] Results { get; set; } = [];

        internal List<int> Asked { get; } = [];

        public CilMethodBody Inline(ManagedMethodBody method)
        {
            Asked.Add(method.Body.MaxStack);
            return Results[Asked.Count - 1];
        }
    }

    private sealed class Calls : IDeclaredClassCallFinder
    {
        internal int Count { get; set; }

        public ImmutableArray<DeclaredClassCall> Find(CilMethodBody body) =>
            [.. Enumerable.Range(0, Count).Select(static index => new DeclaredClassCall(index, Pair, Own))];
    }

    private sealed class Tests : IClassTestWriter
    {
        public CilMethodBody Write(CilMethodBody body, DeclaredClassCall call) => Code(100 + call.Index);
    }

    private sealed class Counter : IReplaceableObjectCounter
    {
        internal Dictionary<int, string[]> Made { get; } = [];

        public IReadOnlyDictionary<string, int> Count(CilMethodBody body) =>
            Made.GetValueOrDefault(body.MaxStack, []).ToDictionary(static name => name, static _ => 1);
    }
}
