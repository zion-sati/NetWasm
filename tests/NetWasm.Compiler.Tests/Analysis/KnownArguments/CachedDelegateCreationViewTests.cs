// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.KnownArguments;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.KnownArguments;

using static KnownArgumentTestKit;

// C#'s cache of a delegate, `ldsfld F; dup; brtrue L; pop; ldnull; ldftn M; newobj D::.ctor; dup; stsfld F; L:`, passed
// to a call: the view drops the load, test and pop when F holds only that delegate, and the call specializer then
// reads the delegate the window makes.
public sealed class CachedDelegateCreationViewTests
{
    private static readonly EntityKey Cache = new(Assembly, 0x04000001);
    private static readonly EntityKey Other = new(Assembly, 0x04000002);
    private static readonly MethodInstanceModel Target = Method("Target", 50, 2);
    private static readonly MethodInstanceModel Invokes = Method("Invokes", 52, 1, returns: false);

    [Fact]
    public void ACacheOfTheOneDelegateItsFieldHoldsReadsAsMadeAfresh()
    {
        var body = Cached();
        var fields = new Fields(true);

        var created = new CachedDelegateCreationView(new CachedDelegateWindowFinder(), fields, new Closures(), Resolver.Instance, new NonFallthroughEntryFinder()).AsCreated(body);

        Assert.All([0, 1, 2, 3], index => Assert.Equal(CilOperation.Nop, created.Instructions[index].Operation));
        Assert.Equal(body.Instructions.Skip(4), created.Instructions.Skip(4));
        Assert.Equal((Cache, DelegateConstructor.CanonicalName, Target.CanonicalName), fields.Asked.Single());
    }

    // The window is matched past nops, and any one-value load may push the target.
    [Theory]
    [InlineData(CilOperation.LoadStaticField)]
    [InlineData(CilOperation.LoadArgument)]
    [InlineData(CilOperation.LoadLocal)]
    public void NopsAndTheTargetsLoadDoNotChangeTheWindow(CilOperation target)
    {
        var body = Body(Method("Caller", 41, 1, returns: false),
            Load(Cache, 0), Row(CilOperation.Nop, 1), Row(CilOperation.Duplicate, 1),
            Row(CilOperation.BranchIfTrue, 2, new CilOperand.BranchTarget(11)), Row(CilOperation.Pop, 1),
            Row(target, 0, target == CilOperation.LoadStaticField ? new CilOperand.Entity(Other) : new CilOperand.Index(0)),
            Calls(CilOperation.LoadFunction, Target, 1), Calls(CilOperation.NewObject, DelegateConstructor, 2), Row(CilOperation.Nop, 1),
            Row(CilOperation.Duplicate, 1), Store(Cache, 2),
            Calls(CilOperation.Call, Invokes, 1), Row(CilOperation.Return, 0));

        var created = new CachedDelegateCreationView(new CachedDelegateWindowFinder(), new Fields(true), new Closures(), Resolver.Instance, new NonFallthroughEntryFinder()).AsCreated(body);

        Assert.All([0, 2, 3, 4], index => Assert.Equal(CilOperation.Nop, created.Instructions[index].Operation));
        Assert.Equal(target, created.Instructions[5].Operation);
    }

    [Theory]
    [InlineData("FieldHoldsOthers")]
    [InlineData("BranchIntoWindow")]
    [InlineData("RegionInWindow")]
    [InlineData("JoinElsewhere")]
    [InlineData("StoresOtherField")]
    [InlineData("TargetIsNoLoad")]
    [InlineData("NoStore")]
    public void AWindowThatIsNotTheCacheStaysAsWritten(string fact)
    {
        var body = fact switch
        {
            "BranchIntoWindow" => Cached(Row(CilOperation.Branch, 0, new CilOperand.BranchTarget(5))),
            "RegionInWindow" => Cached() with
            {
                ExceptionRegions = [new(CilExceptionRegionKind.Finally, 4, 6, 10, 1, null, null)],
            },
            "JoinElsewhere" => Cached(join: 10),
            "StoresOtherField" => Cached(stored: Other),
            "TargetIsNoLoad" => Cached(target: (CilOperation.LoadInt32, new CilOperand.ConstantI4(0), 0)),
            "NoStore" => Body(Method("Caller", 41, 0, returns: false), Load(Cache, 0), Row(CilOperation.Duplicate, 1),
                Row(CilOperation.Pop, 2), Row(CilOperation.Pop, 1), Row(CilOperation.Return, 0)),
            _ => Cached(),
        };

        Assert.Same(body, new CachedDelegateCreationView(new CachedDelegateWindowFinder(), new Fields(fact != "FieldHoldsOthers"), new Closures(), Resolver.Instance, new NonFallthroughEntryFinder()).AsCreated(body));
    }

    // Each instantiation of a generic type has a field of its own.
    [Theory]
    [InlineData("i4", true)]
    [InlineData("i8", false)]
    public void TheWindowStoresTheFieldOfTheInstantiationItLoads(string stored, bool isCache)
    {
        var body = Cached();
        body = body with
        {
            Instructions = body.Instructions
                .SetItem(0, body.Instructions[0] with { Operand = Of("i4") })
                .SetItem(8, body.Instructions[8] with { Operand = Of(stored) }),
        };

        var created = new CachedDelegateCreationView(new CachedDelegateWindowFinder(), new Fields(true), new Closures(), Resolver.Instance, new NonFallthroughEntryFinder()).AsCreated(body);

        Assert.Equal(isCache, !ReferenceEquals(created, body));

        static CilOperand.FieldInstance Of(string argument) => new(new FieldInstanceModel(
            new FieldDefinitionModel(Cache, new(Assembly, 0x02000021), "F", CliValueKind.ManagedReference, IsStatic: true),
            CliTypeIdentity.GenericInstantiation(CliTypeIdentity.Named(Assembly, "Fixture", "Cache`1", false), [CliTypeIdentity.Primitive(argument, argument == "i4" ? CliValueKind.I4 : CliValueKind.I8)]),
            Object));
    }

    // What a closure keeps reads as made afresh too: the code before its creation goes.
    [Fact]
    public void ADelegateAClosureKeepsReadsAsMadeAfresh()
    {
        var body = Cached();

        var created = new CachedDelegateCreationView(new CachedDelegateWindowFinder(), new Fields(false), new Closures(new(1, 2, 4, 9), new(9, 9, 10, 11)), Resolver.Instance, new NonFallthroughEntryFinder()).AsCreated(body);

        Assert.Equal([1, 2, 3, 9], Enumerable.Range(0, 11).Where(index => created.Instructions[index] != body.Instructions[index]));
        Assert.All([1, 2, 3, 9], index => Assert.Equal((CilOperation.Nop, new CilOperand.None()), (created.Instructions[index].Operation, created.Instructions[index].Operand)));
    }

    // Through the view, the call specializer reads the cached delegate and calls a copy over it; without the field's
    // guarantee it reads nothing, since the field's value and the new delegate meet at the call.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheCallSpecializerReadsACachedDelegateThroughTheView(bool holds)
    {
        var body = Cached();
        var specializer = new KnownArgumentCallSpecializer(Analyzer(), Resolver.Instance, new Heighted(new CachedDelegateCreationView(new CachedDelegateWindowFinder(), new Fields(holds), new Closures(), Resolver.Instance, new NonFallthroughEntryFinder())), new Constants(), new NoTypes(), new NoTests(),
            new FixedArgumentValueSelector(Values(), Classifier(new Bodies(Body(Invokes,
                    Argument(0, 0), Row(CilOperation.LoadNull, 1), Row(CilOperation.LoadNull, 2), Calls(CilOperation.CallVirtual, Invoke, 3),
                    Row(CilOperation.Pop, 1), Row(CilOperation.Return, 0))),
                delegateCalls: new DelegateCalls((Target, null))), new NoTests(), new NoTests()), new NoTests());

        var rewritten = specializer.Rewrite(body);

        Assert.Equal(holds ? Copy(Invokes, new KnownArgument(0, new KnownDelegateObject(Comparison, Target))).CanonicalName : Invokes.CanonicalName,
            Assert.IsType<CilOperand.MethodInstance>(rewritten.Instructions[9].Operand).Value.CanonicalName);
        // The body keeps its cache: the view is read, never compiled.
        Assert.Equal(body.Instructions.Take(9), rewritten.Instructions.Take(9));
    }

    [Fact]
    public void RejectsMissingDependenciesAndInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new CachedDelegateCreationView(null!, new Fields(true), new Closures(), Resolver.Instance, new NonFallthroughEntryFinder()));
        Assert.Throws<ArgumentNullException>(() => new CachedDelegateCreationView(new CachedDelegateWindowFinder(), null!, new Closures(), Resolver.Instance, new NonFallthroughEntryFinder()));
        Assert.Throws<ArgumentNullException>(() => new CachedDelegateCreationView(new CachedDelegateWindowFinder(), new Fields(true), null!, Resolver.Instance, new NonFallthroughEntryFinder()));
        Assert.Throws<ArgumentNullException>(() => new CachedDelegateCreationView(new CachedDelegateWindowFinder(), new Fields(true), new Closures(), null!, new NonFallthroughEntryFinder()));
        Assert.Throws<ArgumentNullException>(() => new CachedDelegateCreationView(new CachedDelegateWindowFinder(), new Fields(true), new Closures(), Resolver.Instance, null!));
        Assert.Throws<ArgumentNullException>(() => new CachedDelegateCreationView(new CachedDelegateWindowFinder(), new Fields(true), new Closures(), Resolver.Instance, new NonFallthroughEntryFinder()).AsCreated(null!));
    }

    private static CilMethodBody Cached(
        (CilOperation, CilOperand?, int)? extra = null,
        int join = 9,
        EntityKey? stored = null,
        (CilOperation, CilOperand?, int)? target = null) =>
        Body(Method("Caller", 41, 0, returns: false),
        [
            Load(Cache, 0), Row(CilOperation.Duplicate, 1), Row(CilOperation.BranchIfTrue, 2, new CilOperand.BranchTarget(join)),
            Row(CilOperation.Pop, 1), target ?? Row(CilOperation.LoadNull, 0), Calls(CilOperation.LoadFunction, Target, 1),
            Calls(CilOperation.NewObject, DelegateConstructor, 2), Row(CilOperation.Duplicate, 1), Store(stored ?? Cache, 2),
            Calls(CilOperation.Call, Invokes, 1), Row(CilOperation.Return, 0),
            .. extra is { } row ? [row] : Array.Empty<(CilOperation, CilOperand?, int)>(),
        ]);

    private static (CilOperation, CilOperand?, int) Load(EntityKey field, int height) =>
        Row(CilOperation.LoadStaticField, height, new CilOperand.Entity(field));

    private static (CilOperation, CilOperand?, int) Store(EntityKey field, int height) =>
        Row(CilOperation.StoreStaticField, height, new CilOperand.Entity(field));

    // The view, with the heights its window leaves: the dropped load, test and pop push nothing.
    private sealed class Heighted(ICachedDelegateCreationView view) : ICachedDelegateCreationView
    {
        public CilMethodBody AsCreated(CilMethodBody body)
        {
            var created = view.AsCreated(body);
            if (!ReferenceEquals(created, body))
            {
                Written(created, 0, 0, 0, 0, 0, 1, 2, 1, 2, 1, 0);
            }
            return created;
        }
    }

    private sealed class Closures(params ClosureDelegateCache[] caches) : IClosureDelegateCacheFinder
    {
        public ImmutableArray<ClosureDelegateCache> Find(CilMethodBody body) => [.. caches];
    }

    // Answers every question the same way, and records what it was asked.
    private sealed class Fields(bool holds) : ICachedDelegateFieldClassifier
    {
        internal List<(EntityKey, string, string)> Asked { get; } = [];

        public bool HoldsOnly(CilOperand field, MethodInstanceModel constructor, MethodInstanceModel method)
        {
            Asked.Add((CilOperands.FieldKey(field), constructor.CanonicalName, method.CanonicalName));
            return holds;
        }
    }
}
