// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Fusion.Guards;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Constants;

namespace NetWasm.Compiler.Tests.Analysis.Fusion.Guards;

public sealed class ClassTestProgramReducerTests
{
    private static readonly AssemblyIdentity Assembly = new("ClassTests");
    private static readonly CliTypeIdentity Read = CliTypeIdentity.Named(Assembly, "Fixture", "IRead", isValueType: false);
    private static readonly CliTypeIdentity Listed = CliTypeIdentity.Named(Assembly, "Fixture", "Listed", isValueType: false);
    private static readonly MethodInstanceModel Caller = Method(Listed, 1, isVirtual: false);
    private static readonly MethodInstanceModel Get = Method(Read, 2);
    private static readonly MethodInstanceModel Own = Method(Listed, 3);
    private static readonly MethodInstanceModel Forwards = Method(Listed, 4);
    private readonly Dictionary<string, DispatchCallSiteModel> _sites = new(StringComparer.Ordinal);
    private readonly List<CilInstruction> _body = [];
    private readonly ClassTestChoices _choices = new();

    [Fact]
    public void ACallThatStillDispatchesGetsItsTest()
    {
        Dispatch(10, key: 5);
        Record(5);

        var body = Assert.Single(Reduce());

        Assert.Equal(Caller.CanonicalName, body.Key);
        Assert.True(body.Value.OptimizesAgain);
        Assert.Equal(_body, body.Value.Instructions.SkipLast(1));
        Assert.Empty(Reduce());
    }

    // Every waiting call of the method is tested in one optimization of it.
    [Fact]
    public void AllCallsOfAMethodAreChosenAtOnce()
    {
        Dispatch(10, key: 5);
        Dispatch(20, key: 6);
        Dispatch(30, key: 7);
        Record(5);
        Record(7);

        Assert.Single(Reduce());

        Assert.Equal([5, 7], Chosen());
    }

    // A call that emission makes directly, one nothing recorded, and an instruction that calls nothing.
    [Fact]
    public void OtherCallsStayAsTheyAre()
    {
        Dispatch(10, key: 5);
        _sites.Clear();
        Dispatch(20, key: 6);
        _body.Add(new(30, 31, CilOperation.Nop, new CilOperand.None()) { CallSite = 7 });
        _sites.Add($"{Caller.CanonicalName}@{30:x8}", new(Caller.CanonicalName, 30, Get, [new(Listed, Own)]));
        Record(5);
        Record(7);

        Assert.Empty(Reduce());
        Assert.Empty(Chosen());
    }

    // The later builds find the receivers of a renumbered body's calls by the keys of the method's own.
    [Theory]
    [InlineData(CilOperation.CallVirtual, 0)]
    [InlineData(CilOperation.Call, -1)]
    [InlineData(CilOperation.LoadVirtualFunction, -1)]
    public void NoCallIsTestedBesideOneAnInlinedBodyBrought(CilOperation operation, long key)
    {
        Dispatch(10, key: 5);
        Dispatch(20, key, operation: operation);
        Record(5);

        Assert.Empty(Reduce());
        Assert.Empty(Chosen());
    }

    [Fact]
    public void AnInlinedCallOfAFinalMethodWaitsForNoReceivers()
    {
        Dispatch(10, key: 5);
        Dispatch(20, key: -1, declaration: Method(Listed, 6, isFinal: true));
        Record(5);

        Assert.Single(Reduce());
    }

    // What the test opens would bring such a call.
    [Fact]
    public void ACallOfAMethodThatDispatchesItselfIsNotTested()
    {
        Dispatch(10, key: 5, targets: [Own, Forwards]);
        Dispatch(20, key: 6);
        _sites.Add($"{Forwards.CanonicalName}@{4:x8}", new(Forwards.CanonicalName, 4, Get, [new(Listed, Own)]));
        Record(5);
        Record(6);

        Assert.Single(Reduce());
        Assert.Equal([6], Chosen());
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var calls = new ReceiverDependentCallClassifier();
        var dispatching = new DispatchingMethodCollector(calls);
        Assert.Throws<ArgumentNullException>("receiverDependentCalls", () => new ClassTestProgramReducer(null!, dispatching, _choices));
        Assert.Throws<ArgumentNullException>("dispatching", () => new ClassTestProgramReducer(calls, null!, _choices));
        Assert.Throws<ArgumentNullException>("choices", () => new ClassTestProgramReducer(calls, dispatching, null!));
        Assert.Throws<ArgumentNullException>("program", () => new ClassTestProgramReducer(calls, dispatching, _choices).Reduce(null!, ReachabilityRoots.Empty));
    }

    private void Record(long key) => _choices.Record(Caller.CanonicalName, key);

    private IEnumerable<long> Chosen() => new long[] { 5, 6, 7 }.Where(key => _choices.Contains((Caller.CanonicalName, key)));

    private void Dispatch(int offset, long key, CilOperation operation = CilOperation.CallVirtual, MethodInstanceModel? declaration = null,
        MethodInstanceModel[]? targets = null)
    {
        declaration ??= Get;
        _body.Add(new(offset, offset + 1, operation, new CilOperand.MethodInstance(declaration)) { CallSite = key });
        _sites.Add($"{Caller.CanonicalName}@{offset:x8}",
            new(Caller.CanonicalName, offset, declaration, [.. (targets ?? [Own]).Select(static target => new DispatchTargetModel(Listed, target))]));
    }

    private ImmutableDictionary<string, CilMethodBody> Reduce()
    {
        var calls = new ReceiverDependentCallClassifier();
        var body = new CilMethodBody(Caller.Definition, 8, [], [.. _body, new(1000, 1001, CilOperation.Return, new CilOperand.None())])
        {
            MethodInstance = Caller,
        };
        var method = new ManagedMethodBody(Caller, new(new ControlFlowGraphBuilderFactory().Create().Build(body), ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty, ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty));
        var program = ConstantArgumentProgramReducerTests.Program(method) with
        {
            DispatchCallSites = _sites.ToImmutableDictionary(StringComparer.Ordinal).ToProgramDictionary(),
        };
        return new ClassTestProgramReducer(calls, new DispatchingMethodCollector(calls), _choices).Reduce(program, ReachabilityRoots.Empty);
    }

    private static MethodInstanceModel Method(CliTypeIdentity type, int token, bool isVirtual = true, bool isFinal = false)
    {
        var signature = MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.I4);
        return new(new(new(Assembly, 0x06000000 + token), new(Assembly, 0x02000000 + token), "Get", false, signature, 0x2050)
        {
            IsVirtual = isVirtual,
            IsFinal = isFinal,
        }, type, [], signature);
    }
}
