// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

using static ObjectReplacementFixtures;

public sealed class PlannedCallMeasurerTests
{
    private static readonly MethodInstanceModel Root = Method(9, "Root", isStatic: true, Other);
    private static readonly MethodInstanceModel Next = Method(1, "Next", isStatic: false, Pair);
    private static readonly MethodInstanceModel Close = Method(2, "Close", isStatic: false, Pair);
    private readonly Callees _callees = new();
    private readonly PlannedCallMeasurer _measurer;

    public PlannedCallMeasurerTests() => _measurer = new(_callees, _callees);

    private int? Measure(int limit, bool checksReceiver = false) =>
        _measurer.Measure(Root, new(4, Next, 0) { ChecksReceiver = checksReceiver }, null, Pair, limit);

    [Fact]
    public void TheCalleesInstructionsCountWithThoseItsCallsBringIn()
    {
        _callees.Add(Next, 10, new(2, Close, 0), new(6, Close, 0));
        _callees.Add(Close, 3);

        Assert.Equal(16, Measure(100));
        Assert.Equal(16, Measure(16));
        Assert.Null(Measure(15));
    }

    [Fact]
    public void ACalleeOverTheLimitIsNotFollowed()
    {
        _callees.Add(Next, 10, new ObjectCall(2, Close, 0));

        Assert.Null(Measure(9));
        Assert.Equal(["Next"], _callees.Resolved);
    }

    // Every call is one of the method the bodies end up in, which decides what type initializers have run.
    [Fact]
    public void EveryCallIsAskedOfTheInlinerAsAPlannedCallOfTheMethod()
    {
        _callees.Add(Next, 10, new ObjectCall(2, Close, 0));
        _callees.Add(Close, 3);

        Measure(100);

        Assert.All(_callees.Requests, static request =>
        {
            Assert.Same(Root, request.Caller);
            Assert.True(request.Planned);
            Assert.Equal(CilOperation.Call, request.Call.Operation);
        });
        Assert.Equal(["Next", "Close"], _callees.Resolved);
    }

    // Each is asked with the methods it was inlined through, which decide whether it recurses.
    [Fact]
    public void ACallKeepsItsChainAndThoseItsCalleeMakesAreBehindTheCallee()
    {
        _callees.Add(Next, 10, new ObjectCall(2, Close, 0));
        _callees.Add(Close, 3);
        var chain = InlineChain.Of(Root, null);

        _measurer.Measure(Root, new(4, Next, 0), chain, Pair, 100);

        Assert.Equal([chain, InlineChain.Of(Next, chain)], _callees.Requests.Select(static request => request.Call.InlinedFrom));
    }

    // The inliner then decides whether the callee would throw first for a null receiver.
    [Fact]
    public void ACallThatChecksItsReceiverIsAskedAsOne()
    {
        _callees.Add(Next, 10);

        Measure(100, checksReceiver: true);

        Assert.Equal(CilOperation.CallVirtual, Assert.Single(_callees.Requests).Call.Operation);
    }

    // What an opened callee passes the object on to is planned later, so nothing need be known of it.
    [Fact]
    public void AnOpenedCalleeCountsAlone()
    {
        _callees.Add(Next, 10, new ObjectCall(2, Close, 0));
        _callees.Add(Close, null);

        Assert.Equal(10, _measurer.Measure(Root, new(4, Next, 0) { Opens = true }, null, Pair, 10));
        Assert.Null(_measurer.Measure(Root, new(4, Next, 0) { Opens = true }, null, Pair, 9));
        Assert.Null(_measurer.Measure(Root, new(4, Close, 0) { Opens = true }, null, Pair, 10));
        Assert.Null(Measure(100));
    }

    [Fact]
    public void ACallTheInlinerKeepsAnywhereIsNull()
    {
        _callees.Add(Next, 10, new ObjectCall(2, Close, 0));
        Assert.Null(Measure(100));

        _callees.Add(Close, null);
        Assert.Null(Measure(100));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new PlannedCallMeasurer(null!, _callees));
        Assert.Throws<ArgumentNullException>(() => new PlannedCallMeasurer(_callees, null!));
        Assert.Throws<ArgumentNullException>(() => _measurer.Measure(null!, default, null, Pair, 1));
        Assert.Throws<ArgumentNullException>(() => _measurer.Measure(Root, default, null, null!, 1));
    }

    // Callees of so many instructions, null for one the inliner keeps a call, that pass the object to the calls given.
    private sealed class Callees : IManagedInliningResolver, IParameterUseSummarizer
    {
        private readonly Dictionary<string, (int? Instructions, ImmutableArray<ObjectCall> Calls)> _known = [];

        public List<ManagedInliningRequest> Requests { get; } = [];

        public IEnumerable<string> Resolved => Requests.Select(static request => Name(request));

        public void Add(MethodInstanceModel method, int? instructions, params ObjectCall[] calls) =>
            _known.Add(method.Definition.Name, (instructions, [.. calls]));

        public ParameterUseSummary? Summarize(MethodInstanceModel callee, int argument, CliTypeIdentity exactType) =>
            _known.TryGetValue(callee.Definition.Name, out var known) ? new(false, known.Calls) : null;

        public ManagedInliningPlan? Resolve(ManagedInliningRequest request)
        {
            Requests.Add(request);
            if (_known[Name(request)].Instructions is not { } instructions) return null;
            var code = new CilBuilder();
            for (var index = 1; index < instructions; index++) code.Op(CilOperation.LoadNull);
            return new(((CilOperand.MethodInstance)request.Call.Operand).Value, Body(code.Return())) { ILBytes = instructions };
        }

        private static string Name(ManagedInliningRequest request) =>
            ((CilOperand.MethodInstance)request.Call.Operand).Value.Definition.Name;
    }
}
