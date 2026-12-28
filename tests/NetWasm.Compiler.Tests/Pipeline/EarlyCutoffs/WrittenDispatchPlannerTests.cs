// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

// Methods 2 and 3 are virtual; three types override each, and the last one's override has no function.
public sealed class WrittenDispatchPlannerTests
{
    private static readonly MethodInstanceModel Caller = Method(0x06000001);
    private static readonly MethodInstanceModel Declared = Method(0x06000003, isVirtual: true);
    private static readonly MethodInstanceModel Other = Method(0x06000002, isVirtual: true);
    private static readonly MethodInstanceModel Compiled = Method(0x06000004, isVirtual: true);
    private static readonly MethodInstanceModel Added = Method(0x06000005, isVirtual: true);
    private static readonly MethodInstanceModel Unwritten = Method(0x06000006, isVirtual: true);
    private static readonly WrittenFunctions Functions = new(Program(Compiled), new HashSet<CompiledMethodKey> { CompiledMethodKey.Of(Added) });
    private static readonly ProgramItemHasher Hasher = new();

    // Whichever receivers the call's own bound admits: every call of the declaration goes through the one function.
    [Fact]
    public void ANewDispatchServesEveryOverrideThatHasAFunction()
    {
        var plans = Plan([Declared, Other, Declared]);

        Assert.Equal([Other, Declared], plans.Select(static plan => plan.Declaration));
        Assert.All(plans, static plan => Assert.Equal([Compiled, Added], plan.Targets.Select(static target => target.Method)));
    }

    [Fact]
    public void ADispatchTheProgramHasIsLeftAsItIs() => Assert.Equal([Other], Plan([Declared, Other], ItemOf(Declared)).Select(static plan => plan.Declaration));

    [Fact]
    public void ACallThatDispatchesInItsPlaceNeedsNoFunction() => Assert.Equal([Other], Plan([Declared, Other], inPlace: Declared).Select(static plan => plan.Declaration));

    [Fact]
    public void AVirtualMethodsAddressNeedsNone() => Assert.Empty(Plan([Declared], operation: CilOperation.LoadVirtualFunction));

    // It is written though no edited method calls it and the program has it, once, and with the answers of every type there is.
    [Fact]
    public void ADispatchOfAnAddedTypeIsWritten()
    {
        var plans = Plan([Declared, Other], ItemOf(Declared), concerned: [new(Declared, [new(Added.DeclaringType, Added), new(Unwritten.DeclaringType, Unwritten)]),
            new(Other, [new(Compiled.DeclaringType, Compiled)])]);

        Assert.Equal([Other, Declared], plans.Select(static plan => plan.Declaration));
        Assert.Equal([[Compiled], [Added]], plans.Select(static plan => plan.Targets.Select(static target => target.Method).ToArray()));
    }

    // Only a hot-reload build's analyses have items.
    [Fact]
    public void AnotherBuildsEditsNeedNone() => Assert.Empty(Planner().Plan(Calls([Declared], CilOperation.CallVirtual) with
    {
        Methods = [.. Calls([Declared], CilOperation.CallVirtual).Methods.Select(static method => method with { Items = [] })],
    }, [], FrozenSet<InputFingerprint>.Empty, Functions, EditedMethodFixtures.Metadata()));

    [Fact]
    public void NeedsItsInputs()
    {
        var none = FrozenSet<InputFingerprint>.Empty;

        Assert.Throws<ArgumentNullException>("hasher", () => new WrittenDispatchPlanner(null!, new Policies(null)));
        Assert.Throws<ArgumentNullException>("policies", () => new WrittenDispatchPlanner(Hasher, null!));
        Assert.Throws<ArgumentNullException>("analyzed", () => Planner().Plan(null!, [], none, Functions, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("items", () => Planner().Plan(Edited(), [], null!, Functions, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("functions", () => Planner().Plan(Edited(), [], none, null!, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("metadata", () => Planner().Plan(Edited(), [], none, Functions, null!));
    }

    private static InputFingerprint ItemOf(MethodInstanceModel declared) => Hasher.Hash(ProgramItemKinds.Dispatches, ProgramItemNames.Of(Declaration(declared, CilOperation.CallVirtual)));

    private static DispatchDeclaration Declaration(MethodInstanceModel declared, CilOperation operation) => new(Caller.CanonicalName, 0, declared, operation, null);

    private static ImmutableArray<SharedVirtualDispatchPlan> Plan(MethodInstanceModel[] declared, InputFingerprint? held = null, MethodInstanceModel? inPlace = null,
        CilOperation operation = CilOperation.CallVirtual, params ImmutableArray<AnsweredDeclaration> concerned) =>
        Planner(inPlace).Plan(Calls(declared, operation), concerned, held is { } item ? new[] { item }.ToFrozenSet() : FrozenSet<InputFingerprint>.Empty,
            Functions, EditedMethodFixtures.Metadata());

    private static WrittenDispatchPlanner Planner(MethodInstanceModel? inPlace = null) => new(Hasher, new Policies(inPlace));

    private static EditedMethods Calls(MethodInstanceModel[] declared, CilOperation operation)
    {
        var analysis = EditedMethodFixtures.Analysis(Caller);
        ImmutableArray<DispatchTargetModel> targets = [.. new[] { Compiled, Added, Unwritten }.Select(static method => new DispatchTargetModel(method.DeclaringType, method))];
        return Edited(analysis with
        {
            Items = [new(1, 1)],
            Instructions = analysis.Instructions with { Dispatches = [.. declared.Select((method, position) => new ReachabilityDispatch($"{position}", Declaration(method, operation)))] },
        }) with
        {
            Sites = NoSites with
            {
                DispatchCallSites = declared.Select((method, position) => KeyValuePair.Create($"{position}", new DispatchCallSiteModel(Caller.CanonicalName, 0, method, [targets[0]])))
                    .ToImmutableDictionary(),
                DeclarationTargets = declared.Distinct().ToImmutableDictionary(static method => method.CanonicalName, _ => targets),
            },
        };
    }

    private sealed class Policies(MethodInstanceModel? inPlace) : ISharedVirtualDispatchPolicyFactory, ISharedVirtualDispatchPolicy
    {
        public ISharedVirtualDispatchPolicy Create(IRuntimeIntrinsicRegistry intrinsics) => this;

        public bool Shares(DispatchCallSiteModel site) => site.Declaration != inPlace;
    }
}
