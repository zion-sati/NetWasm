// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.RuntimeAsync.VirtualDirectCalls;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using static NetWasm.Compiler.Tests.Analysis.RuntimeAsync.VirtualDirectCalls.VirtualDirectFixtures;

namespace NetWasm.Compiler.Tests.Analysis.RuntimeAsync.VirtualDirectCalls;

// A lowered method's request before a call it awaits stays where some lowered override takes it; every target that is not
// lowered is planned to decline it, and a call that cannot be served drops its request. The call's targets are scripted.
public sealed class DirectRequestPlannerTests
{
    private readonly FixtureRuntime _runtime = new();
    private readonly Targets _targets = new();
    private readonly Declinable _declinable = new();
    private readonly ProgramFactRecorder _facts = new(null);

    // Each target that is not lowered is planned to decline once, however many calls reach it; one that declines already,
    // also behind the copy of an argument a later pass put first, and a lowered one, are left as they are.
    [Fact]
    public void EachOrdinaryTargetIsPlannedToDeclineOnce()
    {
        var lowered = Method(10, "Lowered", runtimeAsync: true);
        var ordinary = Method(11, "Ordinary");
        var declining = Method(12, "Declining");
        var moved = Method(15, "Moved");
        var second = Method(14, "Second");
        var caller = Request(20, Method(13, "Declared"));
        var other = Request(21, Method(13, "Declared"));
        _targets.ByCaller[caller.Method.CanonicalName] = [lowered, ordinary, declining, moved];
        _targets.ByCaller[other.Method.CanonicalName] = [lowered, ordinary, declining, second];

        var plan = Plan(caller, other, Managed(lowered), Managed(ordinary), Managed(second),
            Managed(declining, Call(_runtime.Get("DeclineDirect")), Return()),
            Managed(moved, Nop(), Slot(CilOperation.LoadArgument), Slot(CilOperation.StoreLocal),
                Call(_runtime.Get("DeclineDirect")), Return()));

        Assert.Equal([ordinary.CanonicalName, second.CanonicalName], plan.Declining.Order(StringComparer.Ordinal));
        Assert.Empty(plan.Dropped);
        Assert.False(plan.IsEmpty);
        Assert.Equal([ordinary.CanonicalName, second.CanonicalName], plan.Names.Order(StringComparer.Ordinal));
        Assert.Equal([caller.Method.CanonicalName, other.Method.CanonicalName], _facts.Answers.DirectVirtualCallers.Order(StringComparer.Ordinal));
    }

    // A call no lowered override takes drops its request, unless the analysis is held to a whole program in which the
    // caller kept one: there the request stays and the ordinary target declines it.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AHeldCallerKeepsItsRequest(bool held)
    {
        var ordinary = Method(11, "Ordinary");
        var caller = Request(20, Method(13, "Declared"));
        var facts = new ProgramFactRecorder(held
            ? new ProgramFactAnswers(OwnershipObserved: true, ContextsMayChange: true, MembersMayChangeStructs: true,
                [caller.Method.CanonicalName])
            : null);
        _targets.ByCaller[caller.Method.CanonicalName] = [ordinary];

        var plan = new DirectRequestPlanner(_targets, _declinable, facts).Plan(Program([caller, Managed(ordinary)]));

        Assert.Equal(held ? [ordinary.CanonicalName] : [], plan.Declining.Order(StringComparer.Ordinal));
        Assert.Equal(held ? [] : [caller.Method.CanonicalName], plan.Dropped.Keys);
        Assert.Equal(held ? [caller.Method.CanonicalName] : [], facts.Answers.DirectVirtualCallers);
    }

    // A call to a lowered method needs nothing, and keeps its request.
    [Fact]
    public void ACallToALoweredMethodKeepsItsRequestAndNeedsNothing()
    {
        var lowered = Method(10, "Lowered", runtimeAsync: true);
        var caller = Request(20, lowered);
        _targets.ByCaller[caller.Method.CanonicalName] = [lowered];

        var plan = Plan(caller, Managed(lowered));

        Assert.True(plan.IsEmpty);
        Assert.Empty(plan.Names);
        Assert.Equal([caller.Method.CanonicalName], _facts.Answers.DirectVirtualCallers);
    }

    // A target that cannot decline leaves the request to the first lowered method the call reaches for a task, so the call
    // keeps none; the targets that could decline are not planned for it.
    [Theory]
    [InlineData("a target that cannot decline")]
    [InlineData("a target with no body here")]
    public void ATargetThatCannotDeclineDropsTheRequest(string kind)
    {
        var lowered = Method(10, "Lowered", runtimeAsync: true);
        var ordinary = Method(11, "Ordinary");
        var blocked = Method(12, "Blocked");
        var caller = Request(20, Method(13, "Declared"));
        _targets.ByCaller[caller.Method.CanonicalName] = [lowered, ordinary, blocked];
        if (kind == "a target that cannot decline") _declinable.Blocked.Add(blocked.Definition.Key);

        var plan = kind == "a target that cannot decline"
            ? Plan(caller, Managed(lowered), Managed(ordinary), Managed(blocked))
            : Plan(caller, Managed(lowered), Managed(ordinary));

        Assert.Equal([caller.Method.CanonicalName], plan.Dropped.Keys);
        Assert.Equal([0], plan.Dropped[caller.Method.CanonicalName]);
        Assert.Empty(plan.Declining);
        Assert.Empty(_facts.Answers.DirectVirtualCallers);
    }

    [Fact]
    public void ACallWhoseTargetsCannotBeReadDropsTheRequest()
    {
        var caller = Request(20, Method(13, "Declared"));
        _targets.ByCaller[caller.Method.CanonicalName] = null;

        var plan = Plan(caller);

        Assert.Equal([0], plan.Dropped[caller.Method.CanonicalName]);
    }

    [Fact]
    public void EveryRequestOfABodyIsPlannedWithItsIndex()
    {
        var declaration = Method(13, "Declared");
        var caller = Managed(Method(20, "Caller"), Call(_runtime.Get("CallDirectVirtual")), Call(declaration, CilOperation.CallVirtual),
            Call(_runtime.Get("CallDirectVirtual")), Call(declaration, CilOperation.CallVirtual), Return());
        _targets.ByCaller[caller.Method.CanonicalName] = null;

        var plan = Plan(caller);

        Assert.Equal([0, 2], plan.Dropped[caller.Method.CanonicalName].Order());
        Assert.Equal([1, 3], _targets.Asked.Select(static call => call.Offset));
    }

    [Fact]
    public void ABodyReachedAsAMethodAndAsAConstructedOneIsPlannedOnce()
    {
        var caller = Request(20, Method(13, "Declared"));
        _targets.ByCaller[caller.Method.CanonicalName] = null;

        var plan = new DirectRequestPlanner(_targets, _declinable, _facts).Plan(Program([caller], [caller]));

        Assert.Single(_targets.Asked);
        Assert.Equal([caller.Method.CanonicalName], plan.Bodies.Keys);
    }

    [Fact]
    public void ABodyWithNoRequestIsNotAsked()
    {
        var body = Managed(Method(20, "Plain"), Nop(), Return());

        var plan = Plan(body);

        Assert.True(plan.IsEmpty);
        Assert.Empty(_targets.Asked);
        Assert.Same(body, plan.Bodies[body.Method.CanonicalName]);
    }

    [Fact]
    public void RejectsMissingDependenciesAndInput()
    {
        Assert.Throws<ArgumentNullException>(() => new DirectRequestPlanner(null!, _declinable, _facts));
        Assert.Throws<ArgumentNullException>(() => new DirectRequestPlanner(_targets, null!, _facts));
        Assert.Throws<ArgumentNullException>(() => new DirectRequestPlanner(_targets, _declinable, null!));
        Assert.Throws<ArgumentNullException>(() => new DirectRequestPlanner(_targets, _declinable, _facts).Plan(null!));
    }

    private DirectRequestPlan Plan(params ManagedMethodBody[] bodies) =>
        new DirectRequestPlanner(_targets, _declinable, _facts).Plan(Program(bodies));

    // A lowered method's request, and the call after it.
    private ManagedMethodBody Request(int token, MethodInstanceModel target) =>
        Managed(Method(token, "Caller"), Call(_runtime.Get("CallDirectVirtual")), Call(target, CilOperation.CallVirtual), Return());

    private sealed class Targets : IVirtualCallTargetFinder
    {
        // The targets each caller's call reaches by the caller's name; null where the call cannot be read.
        public Dictionary<string, MethodInstanceModel[]?> ByCaller { get; } = [];

        public List<(string Caller, int Offset)> Asked { get; } = [];

        public IEnumerable<MethodInstanceModel>? Find(ReachableProgram program, ManagedMethodBody caller, CilInstruction call)
        {
            Asked.Add((caller.Method.CanonicalName, call.Offset));
            return ByCaller[caller.Method.CanonicalName];
        }
    }

    private static CilInstruction Slot(CilOperation operation) => new(0, 1, operation, new CilOperand.Index(0));

    private sealed class Declinable : IDeclinableMethodProver
    {
        public HashSet<EntityKey> Blocked { get; } = [];

        public bool Prove(MethodInstanceModel method) => !Blocked.Contains(method.Definition.Key);
    }
}
