// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.Analysis.Inlining.ReceiverGroups;
using NetWasm.Compiler.Analysis.Inlining.Requests;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Inlining.InliningShapes;

namespace NetWasm.Compiler.Tests.Analysis.Inlining.Requests;

public sealed class InliningRequestReaderTests
{
    private static readonly CilOperand.MethodInstance Read = Of(Instance("Read", false));
    private static readonly CliValueKind[] Address = [CliValueKind.ManagedAddress];

    [Theory]
    [InlineData("Call", true)]
    [InlineData("CallVirtual", true)]
    [InlineData("NewObject", true)]
    [InlineData("LoadFunction", false)]
    public void ACallOrConstructionIsRequested(string operation, bool requested) =>
        Assert.Equal(requested, Reader(Loop(Enum.Parse<CilOperation>(operation))).Read(1) is not null);

    [Theory]
    [InlineData("nothing", true)]
    [InlineData("constrained", false)]
    [InlineData("async request", false)]
    [InlineData("first", true)]
    public void AConstrainedOrRequestedVirtualCallStaysACall(string before, bool requested)
    {
        var call = I(1, CilOperation.CallVirtual, Read);
        var prefix = before switch
        {
            "constrained" => I(0, CilOperation.Constrained, new CilOperand.TypeIdentity(Point)),
            "async request" => I(0, CilOperation.Call, Of(Instance(Method("CallDirectVirtual", 0, isStatic: true),
                CliTypeIdentity.Named(Assembly, "System.Runtime.CompilerServices", "RuntimeAsync", isValueType: false)))),
            _ => I(0, CilOperation.LoadLocalAddress, Local(0)),
        };
        CilInstruction[] code = before == "first" ? [call, I(2, CilOperation.Return)] : [prefix, call, I(2, CilOperation.Return)];

        Assert.Equal(requested, Reader(Producers(Body([Point], code))).Read(code.Length - 2) is not null);
    }

    // Another call's callee never returns by itself, so its body in place of the call does not either.
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void ACallThatNoValueReturnsFromStaysACall(bool ruledOut, bool requested)
    {
        var body = Body([Point],
        [
            I(0, CilOperation.LoadLocalAddress, Local(0)), I(1, CilOperation.CallVirtual, Read), I(2, CilOperation.Pop), I(3, CilOperation.LoadNull),
            I(4, CilOperation.Throw, new CilOperand.NeverRuns { RuledOut = ruledOut }),
        ]);

        Assert.Equal(requested, Reader(Producers(body)).Read(1) is not null);
    }

    [Fact]
    public void ARequestCarriesWhatTheResolverWeighs()
    {
        var group = new LocalReceiverCalls([]);
        var groups = ImmutableDictionary<int, LocalReceiverCalls>.Empty.Add(0, group);
        var producers = Loop(CilOperation.Call);
        var call = producers.Body.Instructions[1];

        var request = Reader(producers, groups, nested: true, conditions: true).Read(1)!;

        Assert.Equal("Caller", request.Caller.Definition.Name);
        Assert.Same(call, request.Call);
        Assert.True(request.Nested && request.InLoop && request.ConditionsLoop && !request.SmallOnly);
        Assert.Equal([0], request.LocalAddressArguments);
        Assert.Same(group, request.ReceiverCalls);

        var plain = Reader(producers, smallOnly: true).Read(1)!;
        Assert.True(plain.SmallOnly && !plain.Nested && !plain.ConditionsLoop);
        Assert.Null(plain.ReceiverCalls);
        // No local's address is the receiver, whatever locals have groups.
        Assert.Null(Reader(producers, groups, local: null).Read(1)!.ReceiverCalls);
    }

    // By its offset, as the planner gives it.
    [Fact]
    public void ACallIsPlannedWhereThePlannerChoseIt()
    {
        var producers = Loop(CilOperation.Call);

        Assert.True(Reader(producers, planned: 1).Read(1)!.Planned);
        Assert.False(Reader(producers, planned: 0).Read(1)!.Planned);
    }

    // A call that names no closed method says nothing of its arguments.
    [Fact]
    public void AnUnresolvedCalleeHasNoAddressArguments()
    {
        var body = Body([Point], [I(0, CilOperation.LoadLocalAddress, Local(0)), I(1, CilOperation.Call), I(2, CilOperation.Return)]);
        Assert.Empty(Reader(Producers(body, [], Address, [])).Read(1)!.LocalAddressArguments);
    }

    [Fact]
    public void ACallOutsideEveryLoopIsNotInOne()
    {
        var body = Body([Point], [I(0, CilOperation.LoadLocalAddress, Local(0)), I(1, CilOperation.Call, Read), I(2, CilOperation.Return)]);
        Assert.False(Reader(Producers(body, [], Address, [])).Read(1)!.InLoop);
    }

    [Fact]
    public void TheFactoryReadsTheCallersAddressesOnce()
    {
        var joined = new Joined();
        var locals = new Locals();
        var factory = new InliningRequestReaderFactory(joined, locals, new Receivers(0), new Conditions(true), new LocalAddressArgumentFinder());
        var producers = Loop(CilOperation.Call);

        var request = factory.Create(Caller(producers), nested: true, smallOnly: true, new HashSet<int> { 1 }).Read(1)!;

        Assert.True(request.Nested && request.SmallOnly && request.ConditionsLoop && request.Planned);
        Assert.Same(locals.Group, request.ReceiverCalls);
        Assert.Same(producers.Body, joined.Body);
        Assert.Same(producers.Stacks, joined.Stacks);
        Assert.Same(producers, locals.Producers);
        Assert.Throws<ArgumentNullException>(() => factory.Create(null!, false, false, new HashSet<int>()));
    }

    // ldloca 0; the call; br 0
    private static StackSlotProducers Loop(CilOperation operation) => Producers(
        Body([Point], [I(0, CilOperation.LoadLocalAddress, Local(0)), I(1, operation, Read), I(2, CilOperation.Branch, Target(0))]),
        [], Address, []);

    private static InliningRequestReader Reader(
        StackSlotProducers producers, ImmutableDictionary<int, LocalReceiverCalls>? groups = null, bool nested = false,
        bool smallOnly = false, bool conditions = false, int? local = 0, params int[] planned) => new(
        Caller(producers), new Joined(), groups ?? ImmutableDictionary<int, LocalReceiverCalls>.Empty, new Receivers(local),
        new Conditions(conditions), new LocalAddressArgumentFinder(), nested, smallOnly, planned.ToHashSet());

    private sealed class Receivers(int? local) : IReceiverLocalReader
    {
        public int? Read(StackSlotProducers producers, int call) => local;
    }

    private sealed class Conditions(bool conditions) : ILoopConditionCallDecider
    {
        public bool ConditionsLoop(CilMethodBody body, ImmutableArray<(int Start, int End)> loops, int call) =>
            conditions && loops.SequenceEqual(LoopSpans.Of(body));
    }

    private sealed class Locals : IReceiverAddressedLocalFinder
    {
        internal LocalReceiverCalls Group { get; } = new([]);

        internal StackSlotProducers? Producers { get; private set; }

        public ImmutableDictionary<int, LocalReceiverCalls> Find(StackSlotProducers producers)
        {
            Producers = producers;
            return ImmutableDictionary<int, LocalReceiverCalls>.Empty.Add(0, Group);
        }
    }

    private sealed class Joined : IJoinedLocalAddressesFactory, IJoinedLocalAddresses
    {
        internal CilMethodBody? Body { get; private set; }

        internal IReadOnlyDictionary<int, ImmutableArray<CliValueKind>>? Stacks { get; private set; }

        public IJoinedLocalAddresses Create(CilMethodBody body, IReadOnlyDictionary<int, ImmutableArray<CliValueKind>> stacks)
        {
            (Body, Stacks) = (body, stacks);
            return this;
        }

        public int? Producer(int consumer, int slot) => null;
    }
}
