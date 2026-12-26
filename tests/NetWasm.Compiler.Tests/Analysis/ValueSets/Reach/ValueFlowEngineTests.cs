// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Analysis.ValueSets;
using NetWasm.Compiler.Analysis.ValueSets.FieldValues;
using NetWasm.Compiler.Analysis.ValueSets.Reach;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.ValueSets.ValueFlowFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ValueSets.Reach;

// Values and the code they let run, found together from the entry point on.
public sealed class ValueFlowEngineTests
{
    private static readonly MethodInstanceModel First = Method(70, "First", Program, true, NoResult);
    private static readonly MethodInstanceModel Second = Method(71, "Second", Program, true, NoResult);
    private static readonly MethodInstanceModel ClassConstructor = Method(72, ".cctor", Node, true, NoResult);
    private static readonly MethodInstanceModel Open = Method(73, "Open", Program, true, NoResult, Kind, Int);

    private static readonly ManagedMethodBody[] Leaves = [Empty(First), Empty(Second)];

    // Take calls First for 3 and Second for 4.
    private static readonly ManagedMethodBody Chooses = Body(Take, [],
        At(CilOperation.LoadArgument, 0), Number(3), To(CilOperation.BranchIfNotEqual, 4), With(CilOperation.Call, First),
        At(CilOperation.LoadArgument, 0), Number(4), To(CilOperation.BranchIfNotEqual, 8), With(CilOperation.Call, Second),
        At(CilOperation.LoadArgument, 0), Op(CilOperation.Return));

    [Fact]
    public void CodeAValueGuardsRunsOnlyWhenTheValueArrives()
    {
        var engine = Run(new View([Calls(3), Chooses, .. Leaves]));
        Assert.Equal(["First", "Main", "Take"], Reached(engine));
        var take = engine.Methods.Single(static method => method.Body.Method == Take);
        Assert.Equal([true, true, true, false, true], take.Runs);
        Assert.Equal("{3}", engine.Graph.Values(new ValueNodeKey(ValueNodeKind.Return, Take.CanonicalName)).ToString());
        Assert.Equal(["First", "Main", "Second", "Take"], Reached(Run(new View([Calls(3), Chooses, .. Leaves]), onlyFeasibleArms: false)));
    }

    // First passes 4 on, and only 4 lets it run: from nothing, it never does.
    [Fact]
    public void AValueOnlyItsOwnGuardedCodeMakesNeverArrives()
    {
        var circular = Body(Take, [],
            At(CilOperation.LoadArgument, 0), Number(4), To(CilOperation.BranchIfNotEqual, 6),
            Number(4), With(CilOperation.Call, Take), Op(CilOperation.Return),
            At(CilOperation.LoadArgument, 0), Op(CilOperation.Return));
        var engine = Run(new View([Calls(2), circular]));
        Assert.Equal("{2}", engine.Graph.Values(new ValueNodeKey(ValueNodeKind.Parameter, Take.CanonicalName)).ToString());
    }

    // First runs for the field's default, which a later reduction reads its load as once no store of it is left. Second would
    // run for a value the field never has.
    [Fact]
    public void AFieldNoStoreReachesHasItsDefault()
    {
        var tests = Body(Main, [],
            With(CilOperation.LoadStaticField, StaticKind), Number(0), To(CilOperation.BranchIfNotEqual, 4), With(CilOperation.Call, First),
            With(CilOperation.LoadStaticField, StaticKind), Number(3), To(CilOperation.BranchIfNotEqual, 8), With(CilOperation.Call, Second),
            Op(CilOperation.Return));
        Assert.Equal(["First", "Main"], Reached(Run(new View([tests, .. Leaves]), alwaysSet: true)));
    }

    // Nothing in the try can throw, so only the leave runs the finally.
    [Fact]
    public void ALeaveRunsTheFinallyItExits()
    {
        var finallyStores = Body(ValueFlowFixtures.Main, [], [new(CilExceptionRegionKind.Finally, 0, 1, 1, 3, null, null)],
            To(CilOperation.Leave, 4), Number(5), With(CilOperation.StoreStaticField, StaticKind), Op(CilOperation.EndFinally),
            Op(CilOperation.Return));
        Assert.Equal("{0, 5}", Default(Run(new View([finallyStores]))));
    }

    // The exception enters the filter, and only the filter's end enters the handler.
    [Fact]
    public void AFilterRunsItsHandler()
    {
        var handlerStores = Body(ValueFlowFixtures.Main, [], [new(CilExceptionRegionKind.Filter, 0, 2, 5, 4, null, 2)],
            Op(CilOperation.LoadNull), Op(CilOperation.Throw),
            Op(CilOperation.Pop), Number(1), Op(CilOperation.EndFilter),
            Op(CilOperation.Pop), Number(5), With(CilOperation.StoreStaticField, StaticKind), To(CilOperation.Leave, 9),
            Op(CilOperation.Return));
        Assert.Equal("{0, 5}", Default(Run(new View([handlerStores]))));
    }

    // An edge the compiler's select gates waits for its condition.
    [Fact]
    public void AGatedValueWaitsForItsCondition()
    {
        var selects = Body(Take, [], Number(7), Number(8), At(CilOperation.LoadArgument, 0), Number(3), Op(CilOperation.CompareEqual),
            Op(CilOperation.Select), With(CilOperation.StoreStaticField, StaticKind), Number(1), Op(CilOperation.Return));
        Assert.Equal("{0, 7}", Default(Run(new View([Calls(3), selects]))));
        Assert.Equal("{0, 8}", Default(Run(new View([Calls(5), selects]))));
    }

    // A dispatched call reaches the targets whose receivers running code makes: Leaf is made only where 4 arrives.
    [Fact]
    public void ADispatchedCallReachesTheReceiversRunningCodeMakes()
    {
        var makesLeaf = Body(Take, [], At(CilOperation.LoadArgument, 0), Number(4), To(CilOperation.BranchIfNotEqual, 5),
            With(CilOperation.NewObject, MakeLeaf), Op(CilOperation.Pop), Number(0), Op(CilOperation.Return));
        ManagedMethodBody[] bodies = [Dispatches(3), makesLeaf, Empty(Make), Empty(MakeLeaf), Returns(Read, 5), Returns(LeafRead, 6)];
        Assert.Equal("{0, 5}", Default(Run(Sited(bodies))));
        Assert.Equal("{0, 5-6}", Default(Run(Sited([Dispatches(4), .. bodies[1..]]))));
        // A receiver no body makes was made some other way.
        Assert.Equal("{0, 5-6}", Default(Run(Sited([Dispatches(3), .. bodies[2..], Returns(Take, 0)]))));
        // The program lists it as made without IL.
        Assert.Equal("{0, 5-6}", Default(Run(Sited(bodies), made: [Leaf])));

        // Makes a node, passes the kind to Take, then reads the node twice: the two calls share a target list.
        static ManagedMethodBody Dispatches(int kind) => Body(Main, [],
            Number(1), With(CilOperation.NewObject, Make), Number(9), With(CilOperation.CallVirtual, Read), With(CilOperation.StoreStaticField, StaticKind),
            Number(kind), With(CilOperation.Call, Take), Op(CilOperation.Pop),
            Number(1), With(CilOperation.NewObject, Make), Number(8), With(CilOperation.CallVirtual, Read), With(CilOperation.StoreStaticField, StaticKind),
            Op(CilOperation.Return));

        static View Sited(ManagedMethodBody[] bodies)
        {
            DispatchTargetModel[] targets = [new(Node, Read), new(Leaf, LeafRead)];
            return new(bodies) { Targets = { [$"{Main.CanonicalName}@3"] = new(targets, targets), [$"{Main.CanonicalName}@11"] = new(targets, targets) } };
        }
    }

    [Fact]
    public void ADispatchedCallsArgumentsReachItsTargets()
    {
        DispatchTargetModel[] targets = [new(Node, Read), new(Leaf, Read)];
        var engine = Run(new View([Body(Main, [], Number(1), With(CilOperation.NewObject, Make), Number(9), With(CilOperation.CallVirtual, Read),
            Op(CilOperation.Pop), Op(CilOperation.Return)), Empty(Make), Returns(Read, 5)])
        { Targets = { [$"{Main.CanonicalName}@3"] = new(targets, targets) } });
        Assert.Equal("{9}", engine.Graph.Values(new ValueNodeKey(ValueNodeKind.Parameter, Read.CanonicalName, 1)).ToString());
    }

    // An array's collection interfaces are static helpers, which take the array first.
    [Fact]
    public void AStaticTargetTakesTheObjectTheCallIsMadeOnFirst()
    {
        var helper = Method(82, "Helper", Program, true, Kind, Node, Kind);
        DispatchTargetModel[] targets = [new(Leaf, helper)];
        var engine = Run(new View([Body(Main, [], Number(1), With(CilOperation.NewObject, Make), Number(9), With(CilOperation.CallVirtual, Read),
            Op(CilOperation.Pop), Op(CilOperation.Return)), Empty(Make), Returns(helper, 5)])
        { Targets = { [$"{Main.CanonicalName}@3"] = new(targets, targets) } }, followsReferences: true);
        Assert.Equal("{9}", engine.Graph.Values(new ValueNodeKey(ValueNodeKind.Parameter, helper.CanonicalName, 1)).ToString());
        Assert.Equal("the object a call is made on", engine.Graph.Cause(new(ValueNodeKind.Parameter, helper.CanonicalName)));
    }

    // A target may take or give a followed type where the call's declaration says another, as a generic one's does.
    [Fact]
    public void ATypeOnlyOneSideFollowsIsAnyValue()
    {
        var declared = Method(80, "Pick", Node, false, Int, Int);
        var picks = Method(81, "Pick", Leaf, false, Kind, Kind);
        DispatchTargetModel[] targets = [new(Leaf, picks)];
        var into = Run(new View([Body(Main, [], Number(1), With(CilOperation.NewObject, Make), Number(9), With(CilOperation.CallVirtual, declared),
            Op(CilOperation.Pop), Op(CilOperation.Return)), Empty(Make), Returns(picks, 5)])
        { Targets = { [$"{Main.CanonicalName}@3"] = new(targets, targets) } });
        Assert.Equal("an argument of a type the analysis does not follow", into.Graph.Cause(new(ValueNodeKind.Parameter, picks.CanonicalName, 1)));

        targets = [new(Leaf, declared)];
        var from = Run(new View([Body(Main, [], Number(1), With(CilOperation.NewObject, Make), Number(9), With(CilOperation.CallVirtual, picks),
            With(CilOperation.StoreStaticField, StaticKind), Op(CilOperation.Return)), Empty(Make), Returns(declared, 5)])
        { Targets = { [$"{Main.CanonicalName}@3"] = new(targets, targets) } });
        Assert.Equal("a target's result of a type the analysis does not follow", from.Graph.Cause(NodeOf(StaticKind)));
    }

    // Code the analysis does not see calls a boundary, an address-taken method and a virtual one whose address is taken,
    // with any arguments; a constructor it calls makes an object.
    [Theory]
    [InlineData("boundary")]
    [InlineData("function")]
    [InlineData("callable")]
    public void AMethodCalledFromOutsideTakesAnyArguments(string how)
    {
        var target = how == "callable" ? Read : Open;
        var main = how == "function" ? Body(Main, [], With(CilOperation.LoadFunction, Open), Op(CilOperation.Pop), Op(CilOperation.Return)) : Empty(Main);
        var engine = Run(new View([main, how == "callable" ? Returns(Read, 1) : Empty(Open)])
        {
            Boundaries = how == "boundary" ? [Open, Open] : [],
            Callables = how == "callable" ? [Read] : [Open],
        });
        Assert.Contains(target.Definition.Name, Reached(engine));
        Assert.Equal("an argument of a method called from outside the program's code",
            engine.Graph.Cause(new(ValueNodeKind.Parameter, target.CanonicalName, target.FirstParameterArgument)));
    }

    [Fact]
    public void AnAddressTakenMethodThatIsNotVirtualIsReachedOnlyWhereItsAddressIsTaken() =>
        Assert.Equal(["Main"], Reached(Run(new View([Empty(Main), Empty(Open)]) { Callables = [Open] })));

    [Fact]
    public void AConstructorCalledFromOutsideMakesAnObject()
    {
        DispatchTargetModel[] targets = [new(Leaf, LeafRead)];
        View Program(MethodInstanceModel[] boundaries) => new([Body(Main, [], Number(1), With(CilOperation.NewObject, Make), Number(9),
            With(CilOperation.CallVirtual, Read), Op(CilOperation.Pop), Op(CilOperation.Return)), Empty(Make), Empty(MakeLeaf), Returns(LeafRead, 5),
            Body(First, [], With(CilOperation.NewObject, MakeLeaf), Op(CilOperation.Pop), Op(CilOperation.Return))])
        {
            Targets = { [$"{Main.CanonicalName}@3"] = new(targets, targets) },
            Boundaries = [.. boundaries],
        };
        Assert.DoesNotContain("Read", Reached(Run(Program([]))));
        Assert.Contains("Read", Reached(Run(Program([MakeLeaf]))));
    }

    [Fact]
    public void AMethodWithoutABodyGivesAnyValue()
    {
        var engine = Run(new View([Calls(3)]));
        Assert.Equal(["Main"], Reached(engine));
        Assert.Equal("a method without a body", engine.Graph.Cause(new(ValueNodeKind.Return, Take.CanonicalName)));
    }

    // The compiler may run an intrinsic's own code instead of its body, and a task gives what its method did later.
    [Fact]
    public void AnIntrinsicAndARuntimeAsyncMethodGiveAnyValue()
    {
        var intrinsic = Run(new View([Calls(3), Returns(Take, 5)]), intrinsic: Take);
        Assert.Equal("an intrinsic", intrinsic.Graph.Cause(new(ValueNodeKind.Return, Take.CanonicalName)));
        Assert.Equal("any", intrinsic.Graph.Values(new ValueNodeKey(ValueNodeKind.Parameter, Take.CanonicalName)).ToString());

        var waits = Take with { Definition = Take.Definition with { IsRuntimeAsync = true } };
        var asynchronous = Run(new View([Calls(3), Returns(waits, 5)]), called: waits);
        Assert.Equal("a runtime-async method's task", asynchronous.Graph.Cause(new(ValueNodeKind.Return, Take.CanonicalName)));
    }

    // With references followed, the object a method is called on may be null only where the call checks: any here.
    [Fact]
    public void AReceiverIsAnyReference()
    {
        var engine = Run(new View([Body(Main, [], Number(1), With(CilOperation.NewObject, Make), Op(CilOperation.Pop), Op(CilOperation.Return)), Empty(Make)]),
            followsReferences: true);
        Assert.Equal("the object a method is called on", engine.Graph.Cause(new(ValueNodeKind.Parameter, Make.CanonicalName)));
    }

    // A class constructor runs once its type's statics or code are used; one no code uses never does.
    [Fact]
    public void AClassConstructorRunsWithItsType()
    {
        var used = new View([Body(Main, [], With(CilOperation.LoadStaticField, StaticKind), Op(CilOperation.Pop), Op(CilOperation.Return)), Stores(ClassConstructor, 6)])
        {
            Entries = [ClassConstructor, ClassConstructor],
        };
        Assert.Equal("{0, 6}", Default(Run(used)));
        Assert.Equal(["Main"], Reached(Run(new View([Empty(Main), Stores(ClassConstructor, 6)]) { Entries = [ClassConstructor] })));
        Assert.Equal([".cctor", ".ctor", "Main"], Reached(Run(new View([Body(Main, [], Number(1), With(CilOperation.NewObject, Make), Op(CilOperation.Pop),
            Op(CilOperation.Return)), Empty(Make), Stores(ClassConstructor, 6)])
        { Entries = [ClassConstructor] })));
        // Any other entry runs from the start.
        Assert.Equal(["First", "Main"], Reached(Run(new View([Empty(Main), Empty(First)]) { Entries = [First] })));
    }

    // The intrinsic that runs a class constructor by its type's handle has no body.
    [Fact]
    public void AClassConstructorRunsOnceItsTypesHandleCanBeGiven()
    {
        var program = new View([Calls(3), Stores(ClassConstructor, 6)]) { Entries = [ClassConstructor] };
        Assert.Equal(["Main"], Reached(Run(program)));
        Assert.Equal([".cctor", "Main"], Reached(Run(program, intrinsic: Take)));
    }

    // Reading or writing a static field by its descriptor runs its class constructor first, as an instruction naming the field would.
    [Theory]
    [InlineData(RuntimeIntrinsic.MemberReadField)]
    [InlineData(RuntimeIntrinsic.MemberWriteField)]
    public void AClassConstructorRunsOnceItsFieldsDescriptorCanBeGiven(RuntimeIntrinsic kind)
    {
        var program = new View([Calls(3), Stores(ClassConstructor, 6)]) { Entries = [ClassConstructor] };
        Assert.Equal(["Main"], Reached(Run(program, intrinsic: Take, intrinsicKind: kind)));
        Assert.Equal(["Main"], Reached(Run(program, reflectedStatics: [Node])));
        Assert.Equal([".cctor", "Main"], Reached(Run(program, intrinsic: Take, intrinsicKind: kind, reflectedStatics: [Node])));
    }

    [Fact]
    public void AHandlerAndAFinallysNextBlockRunWithWhatTheyGuard()
    {
        var guarded = Body(Main, [],
            [new(CilExceptionRegionKind.Catch, 0, 2, 2, 3, null, null) { CatchTypeIdentity = AnyObject }],
            With(CilOperation.Call, First), To(CilOperation.Leave, 5),
            Op(CilOperation.Pop), With(CilOperation.Call, Second), To(CilOperation.Leave, 5), Op(CilOperation.Return));
        Assert.Equal(["First", "Main", "Second"], Reached(Run(new View([guarded, .. Leaves]))));
        var last = Body(Main, [], [new(CilExceptionRegionKind.Finally, 0, 2, 2, 2, null, null)],
            With(CilOperation.Call, First), To(CilOperation.Leave, 4), Op(CilOperation.Nop), Op(CilOperation.EndFinally),
            With(CilOperation.Call, Second), Op(CilOperation.Return));
        Assert.Equal(["First", "Main", "Second"], Reached(Run(new View([last, .. Leaves]))));
    }

    // The program's entry calls it before its own code, though nothing in the program does.
    [Fact]
    public void AMethodTheEntryCallsRunsWithoutACall() => Assert.Equal(["First", "Main"], Reached(Run(new View([Empty(Main), .. Leaves]), entryCalled: "First")));

    // A field starts as zero unless its constructors store it first, and holds any value where a store is not seen.
    [Theory]
    [InlineData(null, false, "{0, 6}")]
    [InlineData(null, true, "{6}")]
    [InlineData("reflection", false, "any")]
    public void AFieldHoldsWhatItsSourcesSay(string? unseen, bool alwaysSet, string expected) => Assert.Equal(expected,
        Default(Run(new View([Stores(Main, 6)]), unseen: unseen, alwaysSet: alwaysSet)));

    private static ManagedMethodBody Empty(MethodInstanceModel method) => Body(method, [], Op(CilOperation.Return));

    private static ManagedMethodBody Returns(MethodInstanceModel method, int value) => Body(method, [], Number(value), Op(CilOperation.Return));

    private static ManagedMethodBody Stores(MethodInstanceModel method, int value) =>
        Body(method, [], Number(value), With(CilOperation.StoreStaticField, StaticKind), Op(CilOperation.Return));

    // Main calls Take with the kind.
    private static ManagedMethodBody Calls(int kind) =>
        Body(Main, [], Number(kind), With(CilOperation.Call, Take), Op(CilOperation.Pop), Op(CilOperation.Return));

    private static string[] Reached(ValueFlowResult found) =>
        [.. found.Methods.Select(static method => method.Body.Method.Definition.Name).Order(StringComparer.Ordinal)];

    private static string Default(ValueFlowResult found) => found.Graph.Values(NodeOf(StaticKind)).ToString();

    private static ValueFlowResult Run(View view, bool onlyFeasibleArms = true, bool followsReferences = false, MethodInstanceModel? intrinsic = null,
        MethodInstanceModel? called = null, string? unseen = null, bool alwaysSet = false, CliTypeIdentity[]? made = null, string? entryCalled = null,
        RuntimeIntrinsic intrinsicKind = RuntimeIntrinsic.RunClassConstructor, CliTypeIdentity[]? reflectedStatics = null)
    {
        var calls = new Renamed(called);
        return new ValueFlowEngineFactory(Summarizers(calls), new MakeableTypeFinder(calls), new Definitions(), new ArgumentTypeReader(), new Intrinsics(intrinsic, intrinsicKind),
            new EntryCalled(entryCalled))
            .Create(view, new(made ?? [], reflectedStatics ?? []), new Unseen(unseen), new AlwaysSet(alwaysSet), new("", followsReferences, onlyFeasibleArms)).Run();
    }

    // Calls the given method where a body names the one of its name.
    private sealed class Renamed(MethodInstanceModel? called) : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) =>
            (instruction.Operand as CilOperand.MethodInstance)?.Value is { } named && named.CanonicalName == called?.CanonicalName
                ? called
                : (instruction.Operand as CilOperand.MethodInstance)?.Value;
    }

    private sealed class Unseen(string? reason) : IUnseenFieldValueReader
    {
        public string? Read(ValueField field) => reason;
    }

    private sealed class AlwaysSet(bool always) : IMembership<EntityKey>
    {
        public bool Contains(EntityKey item) => always;
    }

    private sealed class Intrinsics(MethodInstanceModel? intrinsic, RuntimeIntrinsic kind) : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic found)
        {
            found = kind;
            return method == intrinsic?.Definition.Key;
        }
    }

    // Main is called from outside, with every method that has a body.
    private sealed class View(ManagedMethodBody[] bodies) : IReceiverFlowProgramView
    {
        public Dictionary<string, DispatchTargetList> Targets { get; } = [];

        public IEntryLookup<string, ManagedMethodBody> MethodBodies { get; } =
            Lookups.Of(bodies.ToDictionary(static body => body.Method.CanonicalName));

        public IEnumerable<ManagedMethodBody> Bodies => bodies;

        public IMembership<string> DispatchSites => Lookups.Of(Targets.Keys.ToHashSet());

        public IEntryLookup<string, DispatchTargetList> DispatchTargets => Lookups.Of(Targets);

        public IEntryLookup<object, IReadOnlyCollection<DispatchTargetModel>> CurrentTargets =>
            throw new InvalidOperationException("The lists do not grow.");

        public IEnumerable<MethodInstanceModel> Boundaries { get => field.Prepend(Main); init; } = [];

        public IEnumerable<MethodInstanceModel> Entries { get; init; } = [];

        public IEnumerable<MethodInstanceModel> Callables { get; init; } = [];

        public IEnumerable<CliTypeIdentity> MarshalledStructures => throw new InvalidOperationException("Their fields are not followed.");

        public ReceiverFlowGuards Guards => throw new InvalidOperationException("A finished program has none.");
    }
}
