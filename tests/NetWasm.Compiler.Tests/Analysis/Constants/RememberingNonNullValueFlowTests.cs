// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static NonNullTestSupport;
using static ReferenceCallSourceReaderTests;

public sealed class RememberingNonNullValueFlowTests
{
    private static readonly MethodInstanceModel Caller = Method(1);
    private static readonly MethodInstanceModel Getter = Method(2, isStatic: false, isVirtual: true);
    private static readonly MethodInstanceModel One = Method(3, isStatic: false, isVirtual: true);
    private static readonly MethodInstanceModel Two = Method(4, isStatic: false, isVirtual: true);

    [Fact]
    public void ABodyIsSolvedAgainOnlyWhenItOrItsCallsTargetsChange()
    {
        var counted = new Counting(NonNullTestSupport.Flow());
        var flow = Remembering(counted);
        var body = Virtual();

        var first = flow.Solve(body, Sites(1, One));

        Assert.Same(first, flow.Solve(body, Sites(1, One)));
        Assert.Equal(1, counted.Solved);
        Assert.Equal([One.CanonicalName], first.Returns!);
        Assert.Equal([Two.CanonicalName], flow.Solve(body, Sites(1, Two)).Returns!);
        Assert.Equal(2, counted.Solved);
        // An equal body that is another object is another body: a rewrite made it.
        Assert.NotSame(first, flow.Solve(Virtual(), Sites(1, Two)));
        Assert.Equal(3, counted.Solved);
    }

    [Fact]
    public void VerificationSolvesAgainWhatIsKept()
    {
        var body = Body(Method(1, parameters: [Int32]),
            [New(Owner), StoreLocal(0), Arg(0), Branch(CilOperation.BranchIfTrue, 6), LoadLocal(0), (CilOperation.StoreStaticField, NonNullTestSupport.Field),
                LoadLocal(0), Ret()], locals: [NonNullTestSupport.Object]);
        var counted = new Counting(NonNullTestSupport.Flow());
        var flow = Remembering(counted, verifies: true);

        var first = flow.Solve(body, Sites(1, One));

        Assert.Same(first, flow.Solve(body, Sites(1, One)));
        Assert.Equal(2, counted.Solved);
    }

    [Fact]
    public void VerificationFailsWhereAKeptFlowDiffersFromAFreshOne()
    {
        var body = Virtual();
        var flow = Remembering(new Changing(
            NonNullTestSupport.Flow().Solve(body, Sites(1, One)), NonNullTestSupport.Flow().Solve(body, Sites(1, Two))), verifies: true);
        flow.Solve(body, Sites(1, One));

        var failure = Assert.Throws<InvalidOperationException>(() => flow.Solve(body, Sites(1, One)));

        Assert.Contains(Caller.CanonicalName, failure.Message, StringComparison.Ordinal);
    }

    // A flow matches another of the same body where every block starts with the same needs, and the body returns, stores,
    // tests and calls on the same.
    [Fact]
    public void FlowsMatchWhereTheySayTheSame()
    {
        var need = ImmutableHashSet.Create("A");
        NonNullFlow Flow(ImmutableHashSet<string>? returns, NonNullBlockEntry?[]? entries = null) => new(entries ?? [], null!, returns);
        NonNullBlockEntry Entry(params ImmutableHashSet<string>?[] stack) => new(stack, null!);
        var store = new NonNullFieldStore(new(Assembly, 1), 4, need);

        Assert.True(Flow(need).Matches(Flow(ImmutableHashSet.Create("A"))));
        Assert.True(Flow(null).Matches(Flow(null)));
        Assert.False(Flow(null).Matches(Flow(need)));
        Assert.False(Flow(need).Matches(Flow(null)));
        Assert.False(Flow(need).Matches(Flow([])));
        Assert.True(Flow(null, [null, Entry(need, null)]).Matches(Flow(null, [null, Entry(need, null)])));
        Assert.False(Flow(null, [null]).Matches(Flow(null, [Entry()])));
        Assert.False(Flow(null, [Entry()]).Matches(Flow(null, [null])));
        Assert.False(Flow(null, [Entry(need)]).Matches(Flow(null, [Entry((ImmutableHashSet<string>?)null)])));
        NonNullFlow With(NonNullFieldStore[]? stores = null, int[]? tests = null, int[]? receivers = null) =>
            new([], null!, null) { FieldStores = [.. stores ?? []], ProvenTests = [.. tests ?? []], ProvenReceivers = [.. receivers ?? []] };
        Assert.True(With([store], [1], [2]).Matches(With([store with { Needs = ImmutableHashSet.Create("A") }], [1], [2])));
        Assert.False(With([store]).Matches(With()));
        Assert.False(With([store]).Matches(With([store with { Offset = 5 }])));
        Assert.False(With([store]).Matches(With([store with { Field = new(Assembly, 2) }])));
        Assert.False(With([store]).Matches(With([store with { Needs = null }])));
        Assert.False(With(tests: [1]).Matches(With()));
        Assert.False(With(receivers: [1]).Matches(With()));
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        var reader = new ReferenceCallSourceReader(new Calls());
        Assert.Throws<ArgumentNullException>(() => new RememberingNonNullValueFlow(null!, reader));
        Assert.Throws<ArgumentNullException>(() => new RememberingNonNullValueFlow(NonNullTestSupport.Flow(), null!));
        var flow = Remembering(NonNullTestSupport.Flow());
        Assert.Throws<ArgumentNullException>(() => flow.Solve(null!, Sites(1, One)));
        Assert.Throws<ArgumentNullException>(() => flow.Solve(Virtual(), null!));
    }

    private static ManagedMethodBody Virtual() =>
        Body(Caller, [New(Owner), (CilOperation.CallVirtual, new CilOperand.MethodInstance(Getter)), Ret()]);

    private static RememberingNonNullValueFlow Remembering(INonNullValueFlow flow, bool verifies = false) =>
        new RememberingNonNullValueFlow(flow, new ReferenceCallSourceReader(new Calls()), verifies);

    private sealed class Counting(INonNullValueFlow inner) : INonNullValueFlow
    {
        public int Solved { get; private set; }

        public NonNullFlow Solve(ManagedMethodBody method, IReadOnlyDictionary<string, DispatchCallSiteModel> sites)
        {
            Solved++;
            return inner.Solve(method, sites);
        }
    }

    private sealed class Changing(NonNullFlow first, NonNullFlow then) : INonNullValueFlow
    {
        private NonNullFlow _next = first;

        public NonNullFlow Solve(ManagedMethodBody method, IReadOnlyDictionary<string, DispatchCallSiteModel> sites)
        {
            var solved = _next;
            _next = then;
            return solved;
        }
    }
}
