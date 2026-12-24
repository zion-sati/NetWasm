// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.Analysis.Inlining.Expansion;
using NetWasm.Compiler.Analysis.Inlining.Forwarding;
using NetWasm.Compiler.Analysis.Inlining.ProtectedCallees;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Inlining.Forwarding;
using static NetWasm.Compiler.Tests.Analysis.Inlining.InliningShapes;

namespace NetWasm.Compiler.Tests.Analysis.Inlining.Expansion;

public sealed class CallExpanderTests
{
    private static readonly CilMethodBody CalleeBody = Body([], [I(0, CilOperation.Return)]);
    private static readonly CilInstruction Address = I(0, CilOperation.LoadLocalAddress, Local(0));

    private static readonly CilMethodBody ProtectedBody =
        CalleeBody with { ExceptionRegions = [new(CilExceptionRegionKind.Catch, 0, 1, 1, 1, null, null)] };

    private readonly Writer _plain = new();
    private readonly Writer _continued = new();
    private readonly Writer _protected = new();
    private readonly Sites _sites = new();
    private readonly Forwarding _forwarding = new();
    private readonly Continuations _continuations = new();
    private ConstructedInstance _instance;
    private ValueReceiver? _receiver;
    private int[] _written = [];

    // A static call, whose load of its argument the body repeats.
    [Fact]
    public void AForwardedLoadIsDroppedAndRepeated()
    {
        var caller = Calling(CilOperation.Call);
        var output = Output(caller);
        _forwarding.Forwarded = ImmutableDictionary<int, CilInstruction>.Empty.Add(0, caller.Body.Instructions[0]);

        var expansion = Expander().Expand(caller, 1, Plan(Instance("Callee", true, Integer), CalleeBody), output);

        Assert.Equal(new CallExpansion(1, null, CalleeBody.MaxStack), expansion);
        Assert.Equal(CilOperation.Nop, output.Instructions[0].Instruction.Operation);
        Assert.Equal((false, null), _forwarding.Asked);
        var call = Assert.Single(_plain.Calls);
        Assert.Same(_forwarding.Forwarded, call.Forwarded);
        Assert.Equal((caller.Body.Instructions[1], null, null, false, null),
            (call.Call, call.Receiver, call.Instance, call.TryFollows, call.Continuation));
        Assert.Empty(_continued.Calls);
    }

    // An earlier callee's body stores the load's value and loads it back, so the call takes it from the stack.
    [Fact]
    public void ALoadWhoseValueWasHeldStays()
    {
        var caller = Calling(CilOperation.Call);
        var output = Output(caller);
        var load = caller.Body.Instructions[0];
        _forwarding.Forwarded = ImmutableDictionary<int, CilInstruction>.Empty.Add(0, load).Add(1, load with { Offset = 9 });
        output.Offsets.Add(9, 0);
        output.Hold(load with { Offset = 9 });

        Expander().Expand(caller, 1, Plan(Instance("Callee", true, Integer), CalleeBody), output);

        Assert.Equal([new(0, load)], Assert.Single(_plain.Calls).Forwarded);
        output = Output(caller);
        output.Hold(load);
        _forwarding.Forwarded = ImmutableDictionary<int, CilInstruction>.Empty.Add(0, load);

        Expander().Expand(caller, 1, Plan(Instance("Callee", true, Integer), CalleeBody), output);

        Assert.Empty(_plain.Calls[^1].Forwarded);
        Assert.Equal(load, output.Instructions[0].Instruction);
    }

    [Fact]
    public void AContinuationTakesTheCallersCodeAfterTheCall()
    {
        var caller = Calling(CilOperation.Call);
        _continuations.Plan = new([caller.Body.Instructions[2]], 2);

        var expansion = Expander().Expand(caller, 1, Plan(Instance("Callee", true, Integer), CalleeBody), Output(caller));

        Assert.Equal(2, expansion!.Value.ConsumedThrough);
        Assert.Same(_continuations.Plan, Assert.Single(_continued.Calls).Continuation);
        Assert.Empty(_plain.Calls);
        Assert.Same(caller.Producers.Stacks, _continuations.Request!.InstructionEntryStacks);
    }

    // A callee with regions is written with what the call holds, and no caller code moves into it.
    [Fact]
    public void ACalleeWithExceptionRegionsIsWrittenWithWhatTheCallHolds()
    {
        var caller = Calling(CilOperation.Call);
        _sites.Site = new([Point]);

        Assert.NotNull(Expander().Expand(caller, 1, Plan(Instance("Callee", true, Integer), ProtectedBody), Output(caller)));

        Assert.Same(_sites.Site, Assert.Single(_protected.Calls).Site);
        Assert.Empty(_plain.Calls);
        Assert.Null(_continuations.Request);
    }

    // The value receiver would be dropped from the caller, so the site is asked for first.
    [Fact]
    public void ACallThatCannotTakeRegionsIsLeftAsItWas()
    {
        var caller = Calling(CilOperation.Call);
        var output = Output(caller);
        _receiver = new(Address);

        Assert.Null(Expander().Expand(caller, 1, Plan(Instance("Read", false), ProtectedBody), output));

        Assert.Equal(Address, output.Instructions[0].Instruction);
        Assert.Empty(_protected.Calls);
    }

    // The caller's code never moves across an exception region's boundary; a try right after the call is noted.
    [Theory]
    [InlineData(2, true)]
    [InlineData(0, false)]
    public void ACallerWithExceptionRegionsKeepsItsCode(int tryOffset, bool follows)
    {
        var caller = Calling(CilOperation.Call, new CilExceptionRegion(CilExceptionRegionKind.Catch, tryOffset, 1, 1, 1, null, null));

        Expander().Expand(caller, 1, Plan(Instance("Callee", true, Integer), CalleeBody), Output(caller));

        Assert.Null(_continuations.Request);
        Assert.Equal(follows, Assert.Single(_plain.Calls).TryFollows);
    }

    [Fact]
    public void AValueTypesReceiverIsReadWhereItIs()
    {
        var caller = Calling(CilOperation.Call);
        var output = Output(caller);
        _receiver = new(Address);

        Expander().Expand(caller, 1, Plan(Instance("Read", false), CalleeBody), output);

        Assert.Equal(CilOperation.Nop, output.Instructions[0].Instruction.Operation);
        Assert.Same(Address, Assert.Single(_plain.Calls).Receiver);
        Assert.Equal((true, null), _forwarding.Asked);
    }

    [Fact]
    public void ASpilledReceiverIsAnArgumentLikeAnyOther()
    {
        var caller = Calling(CilOperation.Call);
        var output = Output(caller);
        _receiver = new(null);

        Assert.NotNull(Expander().Expand(caller, 1, Plan(Instance("Read", false), CalleeBody), output));

        Assert.Equal(Address, output.Instructions[0].Instruction);
        Assert.Null(Assert.Single(_plain.Calls).Receiver);
        Assert.Equal((false, null), _forwarding.Asked);
    }

    // A reference type's receiver is a value, which the receiver reader is not asked about.
    [Fact]
    public void AReferenceTypesReceiverIsNotAnAddress()
    {
        var caller = Calling(CilOperation.CallVirtual);
        var box = CliTypeIdentity.Named(Assembly, "Fixture", "Box", isValueType: false);

        Assert.NotNull(Expander().Expand(caller, 1, Plan(Instance(Method("Read", 0, false), box), CalleeBody), Output(caller)));
    }

    [Fact]
    public void AReceiverNotPassedByAddressKeepsTheCall()
    {
        var caller = Calling(CilOperation.Call);

        Assert.Null(Expander().Expand(caller, 1, Plan(Instance("Read", false), CalleeBody), Output(caller)));

        Assert.Empty(_plain.Calls);
        Assert.Null(_forwarding.Asked);
    }

    // The constructor reads its instance as the address of the local, and no continuation is asked for.
    [Fact]
    public void AConstructedValueIsReachedByItsLocalsAddress()
    {
        var caller = Calling(CilOperation.NewObject);
        _instance = new(3, 2);

        var expansion = Expander().Expand(caller, 1, Plan(Instance(".ctor", false), CalleeBody), Output(caller));

        Assert.Equal(new CallExpansion(1, 2, CalleeBody.MaxStack + 1), expansion);
        var call = Assert.Single(_plain.Calls);
        Assert.Equal(call.Synthesize(CilOperation.LoadLocalAddress, Local(3)), call.Receiver);
        Assert.Equal(_instance, call.Instance);
        Assert.Equal((true, 3), _forwarding.Asked);
        Assert.Null(_continuations.Request);
    }

    [Fact]
    public void AConstructorThatWritesItsReceiverStaysACall()
    {
        var caller = Calling(CilOperation.NewObject);
        _written = [0];

        Assert.Null(Expander().Expand(caller, 1, Plan(Instance(".ctor", false), CalleeBody), Output(caller)));
        Assert.Empty(_plain.Calls);
    }

    [Fact]
    public void ItNeedsItsInputs()
    {
        var caller = Calling(CilOperation.Call);
        var plan = Plan(Instance("Callee", true), CalleeBody);
        Assert.Throws<ArgumentNullException>(() => Expander().Expand(null!, 1, plan, Output(caller)));
        Assert.Throws<ArgumentNullException>(() => Expander().Expand(caller, 1, null!, Output(caller)));
        Assert.Throws<ArgumentNullException>(() => Expander().Expand(caller, 1, plan, null!));
    }

    private CallExpander Expander() => new(
        new GivenArgumentWrites(_written), new Placer(_instance), new Receivers(_receiver), _forwarding, _continuations, _plain, _continued,
        _sites, _protected);

    // ldloca 0; the call; ret
    private static InliningCaller Calling(CilOperation operation, params CilExceptionRegion[] regions) => Caller(Producers(
        Body([Point], [Address, I(1, operation), I(2, CilOperation.Return)]) with { ExceptionRegions = [.. regions] },
        [], [CliValueKind.ManagedAddress], []));

    private static InliningOutput Output(InliningCaller caller)
    {
        var output = new InliningOutput(caller.Body);
        output.Offsets.Add(0, 0);
        output.Keep(caller.Body.Instructions[0]);
        return output;
    }

    private sealed class Writer : ICalleeWriter
    {
        internal List<InlinedCall> Calls { get; } = [];

        public void Write(InlinedCall call, InliningOutput output) => Calls.Add(call);
    }

    private sealed class Sites : IProtectedCallSiteReader
    {
        internal ProtectedCallSite? Site { get; set; }

        public ProtectedCallSite? Read(InliningCaller caller, int call, ManagedInliningPlan plan) => Site;
    }

    private sealed class Placer(ConstructedInstance instance) : IConstructedInstancePlacer
    {
        public ConstructedInstance Place(StackSlotProducers producers, int construction, CliTypeIdentity type, InliningOutput output) =>
            instance;
    }

    private sealed class Receivers(ValueReceiver? receiver) : IValueReceiverReader
    {
        public ValueReceiver? Read(InliningCaller caller, int call, ManagedInliningPlan plan) => receiver;
    }

    private sealed class Forwarding : IForwardedArgumentFinder
    {
        internal ImmutableDictionary<int, CilInstruction> Forwarded { get; set; } = ImmutableDictionary<int, CilInstruction>.Empty;

        internal (bool Bound, int? Instance)? Asked { get; private set; }

        public ImmutableDictionary<int, CilInstruction> Find(
            InliningCaller caller, int call, ManagedInliningPlan plan, bool isReceiverBound, int? instance)
        {
            Asked = (isReceiverBound, instance);
            return Forwarded;
        }
    }

    private sealed class Continuations : ITerminalContinuationInliningPlanner
    {
        internal TerminalContinuationInliningPlan? Plan { get; set; }

        internal TerminalContinuationInliningRequest? Request { get; private set; }

        TerminalContinuationInliningPlan? ITerminalContinuationInliningPlanner.Plan(TerminalContinuationInliningRequest request)
        {
            Request = request;
            return Plan;
        }
    }
}
