// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using Code = (NetWasm.Compiler.Core.CilOperation Operation, NetWasm.Compiler.Core.CilOperand? Operand);

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static NonNullTestSupport;

// The three finders composed, with their collaborators faked: which candidates every store keeps, given what each store
// needs. A store may need calls that return no null and other kept fields; a field one of whose stores may be null,
// needs anything else, or was not recorded by the flow is lost, and so is every field whose stores need a lost one.
// A program that loads no reference field has no candidates, and a constructor that hands its object to a constructor
// the program has no body for loses every field.
public sealed class NeverNullFieldFinderTests
{
    private static readonly EntityKey HolderKey = new(Assembly, 0x02000001);
    private static readonly FieldDefinitionModel First = new(new(Assembly, 0x04000021), HolderKey, "first", CliValueKind.ManagedReference, false);
    private static readonly FieldDefinitionModel Second = new(new(Assembly, 0x04000022), HolderKey, "second", CliValueKind.ManagedReference, false);
    private static readonly FieldDefinitionModel Number = new(new(Assembly, 0x04000023), HolderKey, "number", CliValueKind.I4, false);
    private static readonly MethodInstanceModel Constructor = Method(1, returns: Void, isStatic: false, name: ".ctor");
    private static readonly MethodInstanceModel Unknown = Method(2, returns: Void, isStatic: false, name: ".ctor");
    private const string NonNullCall = "Fixture.Factories::Make";
    private const int FirstStore = 2;
    private const int SecondStore = 8;

    // Both stores of the constructor: first's, then second's, each after a load of its field.
    private static readonly Code[] StoresBoth =
    [
        This(), Null(), Store(First), This(), Load(First), Pop(),
        This(), Null(), Store(Second), This(), Load(Second), Pop(), Ret(),
    ];

    [Fact]
    public void StoresThatNeedOnlyNonNullCallsAndKeptFieldsKeepTheirFields() =>
        Assert.Equal([First.Key, Second.Key], Find(StoresBoth,
            [new(First.Key, FirstStore, [NonNullCall]), new(Second.Key, SecondStore, [NonNullFlow.FieldNeed(First.Key)])]));

    [Fact]
    public void AFieldWhoseStoreNeedsALostFieldIsLostToo()
    {
        // First's store may be null, so second, which needs it, goes too.
        Assert.Empty(Find(StoresBoth,
            [new(First.Key, FirstStore, null), new(Second.Key, SecondStore, [NonNullFlow.FieldNeed(First.Key)])]));
        // A call that may return null.
        Assert.Equal([Second.Key], Find(StoresBoth,
            [new(First.Key, FirstStore, ["Fixture.Factories::Maybe"]), new(Second.Key, SecondStore, [NonNullCall])]));
    }

    [Fact]
    public void AStoreTheFlowDidNotRecordMayStoreAnything() =>
        Assert.Equal([Second.Key], Find(StoresBoth, [new(Second.Key, SecondStore, [NonNullCall])]));

    [Fact]
    public void AProgramThatLoadsNoReferenceFieldHasNone() =>
        Assert.Empty(Find([This(), (CilOperation.LoadField, Operand(Number)), Pop(), Ret()], []));

    [Fact]
    public void AConstructorHandingItsObjectToOneWithNoBodyLosesItsFields() =>
        Assert.Empty(Find(StoresBoth,
            [new(First.Key, FirstStore, [NonNullCall]), new(Second.Key, SecondStore, [NonNullCall])], handedTo: Unknown));

    private static ImmutableHashSet<EntityKey> Find(Code[] constructor, NonNullFieldStore[] stores, MethodInstanceModel? handedTo = null)
    {
        var body = Body(Constructor, constructor);
        var program = new ReachableProgram(null, ImmutableDictionary<EntityKey, ManagedMethodBody>.Empty.Add(Constructor.Definition.Key, body).ToProgramDictionary(),
            [], [], [], [], [], [], ImmutableDictionary<EntityKey, MethodRootMap>.Empty,
            ImmutableDictionary<CliTypeIdentity, MethodInstanceModel>.Empty, []);
        var chains = new BaseTypeChainReader(new NoBaseTypes(), new Definitions());
        var finder = new NeverNullFieldFinder(
            new NeverNullFieldCandidateFinder(new Fields(), new Defaults(), new RuntimeFields(), new BuiltWithIL(), chains),
            new InitializedFieldFinder(new InstanceStores(handedTo), new Keeping(), new ClassStores(), new CreatingMethodFinder(), new NoCreatedStores(), chains),
            new NonNullStoredFieldFinder(new RecordedFlow(stores), new Returns()));
        return finder.Find(program);
    }

    private static Code This() => Arg(0);

    private static CilOperand.FieldInstance Operand(FieldDefinitionModel field) =>
        new CilOperand.FieldInstance(new(field, Owner, field.FieldType == CliValueKind.I4 ? Int32 : Object));

    private static Code Store(FieldDefinitionModel field) => (CilOperation.StoreField, Operand(field));

    private static Code Load(FieldDefinitionModel field) => (CilOperation.LoadField, Operand(field));

    private sealed class RecordedFlow(NonNullFieldStore[] stores) : INonNullValueFlow
    {
        public NonNullFlow Solve(ManagedMethodBody method, IReadOnlyDictionary<string, DispatchCallSiteModel> sites) =>
            new([], null!, null) { FieldStores = [.. stores] };
    }

    private sealed class Returns : INonNullReturnFinder
    {
        public NonNullCalls Find(IReadOnlyList<ManagedMethodBody> bodies, IReadOnlyDictionary<string, DispatchCallSiteModel> sites) =>
            new(new HashSet<string>(StringComparer.Ordinal) { NonNullCall }, sites);
    }

    // Every constructor stores every field, unless it hands its object to a constructor whose keeping is asked.
    private sealed class InstanceStores(MethodInstanceModel? handedTo) : IInstanceConstructorFieldStores
    {
        public ImmutableHashSet<EntityKey> Stored(ManagedMethodBody constructor, IReadOnlyCollection<EntityKey> fields,
            Func<MethodInstanceModel, ImmutableHashSet<EntityKey>?> chained, Func<MethodInstanceModel, bool> keeps) =>
            handedTo is null || keeps(handedTo) ? [.. fields] : [];
    }

    private sealed class Keeping : IConstructorObjectKeeping
    {
        public bool Keeps(ManagedMethodBody constructor, Func<MethodInstanceModel, bool> keeps) => true;
    }

    private sealed class NoCreatedStores : ICreatedObjectFieldStores
    {
        public ImmutableHashSet<EntityKey> Stored(ManagedMethodBody method, IReadOnlyCollection<EntityKey> fields, Func<MethodInstanceModel, bool> keeps) =>
            throw new InvalidOperationException("no method of the program creates an object itself");
    }

    private sealed class ClassStores : IClassConstructorFieldStores
    {
        public ImmutableHashSet<EntityKey> StoredFirst(ManagedMethodBody classConstructor, IReadOnlyCollection<EntityKey> fields) => [.. fields];
    }

    private sealed class Fields : IFieldRepository
    {
        public FieldDefinitionModel GetField(EntityKey key) => new[] { First, Second, Number }.Single(field => field.Key == key);
    }

    private sealed class Defaults : IInstanceFieldDefaults
    {
        public CilInstruction? Default(FieldDefinitionModel field) => new(0, 1, CilOperation.LoadNull, new CilOperand.None());
    }

    private sealed class RuntimeFields : IRuntimeWrittenFields
    {
        public bool IsWritten(FieldDefinitionModel field) => false;
    }

    private sealed class BuiltWithIL : IBuiltWithoutILBaseTypes
    {
        public bool Contains(EntityKey type) => false;
    }

    private sealed class NoBaseTypes : IBaseTypeResolver
    {
        public CliTypeIdentity? Resolve(CliTypeIdentity type) => null;
    }

    private sealed class Definitions : ITypeDefinitionResolver
    {
        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) => new(HolderKey, "Fixture", "Factories", false, [], []);
    }
}
