// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static NonNullTestSupport;

// Which candidates every reachable constructor leaves set, with what each constructor stores faked: a static every class
// constructor of its type stores first, an instance field every constructor of each type whose chain holds it stores.
public sealed class InitializedFieldFinderTests
{
    private static readonly EntityKey Holder = new(Assembly, 0x02000001);
    private static readonly EntityKey Derived = new(Assembly, 0x02000002);
    private static readonly EntityKey Lonely = new(Assembly, 0x02000003);
    private static readonly EntityKey ObjectType = new(Assembly, 0x02000004);
    private static readonly CliTypeIdentity HolderType = CliTypeIdentity.Named(Assembly, "Fixture", "Holder", false);
    private static readonly CliTypeIdentity DerivedType = CliTypeIdentity.Named(Assembly, "Fixture", "Derived", false);
    private static readonly CliTypeIdentity LonelyType = CliTypeIdentity.Named(Assembly, "Fixture", "Lonely", false);
    private static readonly FieldDefinitionModel Own = Field(0x21, Holder);
    private static readonly FieldDefinitionModel Other = Field(0x22, Holder);
    private static readonly FieldDefinitionModel DerivedOwn = Field(0x23, Derived);
    private static readonly FieldDefinitionModel First = Field(0x24, Holder, isStatic: true);
    private static readonly FieldDefinitionModel Later = Field(0x25, Holder, isStatic: true);
    private static readonly FieldDefinitionModel LonelyField = Field(0x26, Lonely);
    private static readonly FieldDefinitionModel LonelyStatic = Field(0x27, Lonely, isStatic: true);
    private static readonly MethodInstanceModel HolderClass = Constructor(1, Holder, HolderType, isStatic: true);
    private static readonly MethodInstanceModel HolderNew = Constructor(2, Holder, HolderType);
    private static readonly MethodInstanceModel HolderCopy = Constructor(3, Holder, HolderType);
    private static readonly MethodInstanceModel DerivedNew = Constructor(4, Derived, DerivedType);
    private static readonly MethodInstanceModel BaseNew = Constructor(5, ObjectType, CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference));

    // A static its class constructor stores first is set; one it stores later, or of a type with no class constructor,
    // is not.
    [Fact]
    public void AStaticIsSetWhenEveryClassConstructorStoresItFirst() =>
        Assert.Equal([First.Key], Find([HolderClass], [First, Later, LonelyStatic], classStores: [First.Key]).Keys);

    [Fact]
    public void AnInstanceFieldIsSetWhenEveryConstructorOfItsTypeStoresIt()
    {
        Assert.Equal([Own.Key, Other.Key], Find([HolderNew, HolderCopy], [Own, Other], stores: (_, fields, _, _) => [.. fields]).Keys);
        Assert.Equal([Own.Key], Find([HolderNew, HolderCopy], [Own, Other],
            stores: (constructor, fields, _, _) => constructor == HolderNew ? [.. fields] : [Own.Key]).Keys);
    }

    // A derived type's constructors are read for its base type's fields too: an object of it holds them.
    [Fact]
    public void ABaseTypesFieldMustBeSetByTheDerivedConstructorsToo()
    {
        Assert.Equal([Own.Key, DerivedOwn.Key], Find([HolderNew, DerivedNew], [Own, DerivedOwn], stores: (_, fields, _, _) => [.. fields]).Keys);
        var asked = new List<EntityKey[]>();
        Assert.Equal([DerivedOwn.Key], Find([HolderNew, DerivedNew], [Own, DerivedOwn], stores: (constructor, fields, _, _) =>
        {
            asked.Add([.. fields]);
            return constructor == DerivedNew ? [DerivedOwn.Key] : [.. fields];
        }).Keys);
        Assert.Contains(asked, fields => fields.ToHashSet().SetEquals([Own.Key, DerivedOwn.Key]));
    }

    // A chained constructor's answer is the one its last reading gave, read again until no reading changes.
    [Fact]
    public void AChainedConstructorsAnswerIsReadToTheFixedPoint()
    {
        var chainedAnswers = new List<int>();
        Assert.Equal([Own.Key], Find([HolderNew, HolderCopy], [Own, Other], stores: (constructor, fields, chained, _) =>
        {
            if (constructor == HolderCopy) return [Own.Key];
            var answer = chained(HolderCopy)!;
            chainedAnswers.Add(answer.Count);
            return answer;
        }).Keys);
        // Every field at first, then what HolderCopy stores.
        Assert.Equal([2, 1, 1], chainedAnswers);
    }

    // Whether a base constructor keeps its object is asked once a constructor; one with no body keeps nothing, and a
    // cycle of constructors, which never returns, keeps nothing either.
    [Fact]
    public void KeepingIsReadOnceAConstructorAndACycleKeepsNothing()
    {
        var keeping = new Keeping(_ => true);
        Assert.Equal([Own.Key], Find([HolderNew, HolderCopy, BaseNew], [Own], keeping: keeping,
            stores: (_, fields, _, keeps) => keeps(BaseNew) ? [.. fields] : []).Keys);
        Assert.Equal([BaseNew], keeping.Asked);
        Assert.Empty(Find([HolderNew], [Own], stores: (_, fields, _, keeps) => keeps(BaseNew) ? [.. fields] : []));
        var cycle = new Keeping(keeps => keeps(HolderCopy));
        Assert.Empty(Find([HolderNew, HolderCopy], [Own], keeping: cycle, stores: (_, fields, _, keeps) => keeps(HolderCopy) ? [.. fields] : []));
        // The cycle's second ask finds the answer set to nothing before the first was read.
        Assert.Equal([HolderCopy], cycle.Asked);
    }

    // Its constructor's code runs in the method that creates the object, so that method answers for the fields of the type
    // and its base types, beside the constructors the program has.
    [Fact]
    public void AMethodThatCreatesAnObjectMustSetItsFieldsToo()
    {
        var created = new CreatedStores([Own.Key, DerivedOwn.Key]);
        Assert.Equal([Own.Key, DerivedOwn.Key], Find([HolderNew], [Own, Other, DerivedOwn], stores: (_, fields, _, _) => [.. fields],
            created: created, creates: [DerivedType]).Keys);
        Assert.Equal([DerivedOwn.Key, Own.Key, Other.Key], created.Asked);
        // With no constructor in the program at all.
        Assert.Equal([Own.Key], Find([], [Own, Other], created: new([Own.Key]), creates: [HolderType]).Keys);
    }

    // Each type the method creates has its own fields.
    [Fact]
    public void AMethodThatCreatesTwoTypesSetsTheFieldsOfBoth()
    {
        var created = new CreatedStores([Own.Key]);
        Assert.Equal([Own.Key], Find([], [Own, LonelyField], created: created, creates: [HolderType, LonelyType]).Keys);
        Assert.Equal([Own.Key, LonelyField.Key], created.Asked);
    }

    // The creation's body is System.Object's constructor, which sets nothing of the class it is named as.
    [Fact]
    public void ACreationIsNoConstructorOfTheClass() =>
        Assert.Equal([Own.Key], Find([HolderNew, BaseNew with { DeclaringType = HolderType, CreatesOnly = true }], [Own],
            stores: (constructor, fields, _, _) => constructor == HolderNew ? [.. fields] : []).Keys);

    [Fact]
    public void AFieldOfATypeNeverConstructedIsNotSet() =>
        Assert.Equal([Own.Key], Find([HolderNew], [LonelyField, Own], stores: (_, fields, _, _) => [.. fields]).Keys);

    [Fact]
    public void AMissingArgumentFails()
    {
        var finder = Finder((_, _, _, _) => [], new Keeping(_ => true), []);
        Assert.Throws<ArgumentNullException>(() => finder.Find(null!, new Dictionary<EntityKey, FieldDefinitionModel>()));
        Assert.Throws<ArgumentNullException>(() => finder.Find([], null!));
    }

    private static FieldDefinitionModel Field(int token, EntityKey type, bool isStatic = false) =>
        new(new(Assembly, 0x04000000 + token), type, $"f{token:x}", CliValueKind.ManagedReference, isStatic);

    private static MethodInstanceModel Constructor(int token, EntityKey type, CliTypeIdentity identity, bool isStatic = false)
    {
        var signature = new MethodSignatureModel(Void, []);
        return new(new MethodDefinitionModel(new(Assembly, 0x06000000 + token), type, isStatic ? ".cctor" : ".ctor", isStatic, signature, 1),
            identity, [], signature);
    }

    private static IReadOnlyDictionary<EntityKey, FieldDefinitionModel> Find(MethodInstanceModel[] constructors,
        FieldDefinitionModel[] candidates, Stores? stores = null, Keeping? keeping = null, EntityKey[]? classStores = null,
        CreatedStores? created = null, CliTypeIdentity[]? creates = null) =>
        Finder(stores ?? ((_, _, _, _) => []), keeping ?? new Keeping(_ => false), classStores ?? [], created, creates)
            .Find([.. constructors.Select(static constructor => Body(constructor, [Ret()]))],
                candidates.ToDictionary(static field => field.Key, static field => field));

    private static InitializedFieldFinder Finder(Stores stores, Keeping keeping, EntityKey[] classStores, CreatedStores? created = null,
        CliTypeIdentity[]? creates = null) =>
        new(new InstanceStores(stores), keeping, new ClassStores(classStores), new Creating(creates ?? []), created ?? new([]), new Chains());

    private delegate ImmutableHashSet<EntityKey> Stores(MethodInstanceModel constructor, IReadOnlyCollection<EntityKey> fields,
        Func<MethodInstanceModel, ImmutableHashSet<EntityKey>?> chained, Func<MethodInstanceModel, bool> keeps);

    private sealed class InstanceStores(Stores stores) : IInstanceConstructorFieldStores
    {
        public ImmutableHashSet<EntityKey> Stored(ManagedMethodBody constructor, IReadOnlyCollection<EntityKey> fields,
            Func<MethodInstanceModel, ImmutableHashSet<EntityKey>?> chained, Func<MethodInstanceModel, bool> keeps) =>
            stores(constructor.Method, fields, chained, keeps);
    }

    // Records which constructor's keeping is read; answers through the finder's own keeps, so a cycle can close.
    private sealed class Keeping(Func<Func<MethodInstanceModel, bool>, bool> answer) : IConstructorObjectKeeping
    {
        public List<MethodInstanceModel> Asked { get; } = [];

        public bool Keeps(ManagedMethodBody constructor, Func<MethodInstanceModel, bool> keeps)
        {
            Asked.Add(constructor.Method);
            return answer(keeps);
        }
    }

    // One method that creates an object of each type, if there is any.
    private sealed class Creating(CliTypeIdentity[] types) : ICreatingMethodFinder
    {
        public IEnumerable<CreatingMethod> Find(IReadOnlyList<ManagedMethodBody> bodies) =>
            types.Length == 0 ? [] : [new(Body(Method(0x50, returns: Void), [Ret()]), [.. types])];
    }

    private sealed class CreatedStores(EntityKey[] stored) : ICreatedObjectFieldStores
    {
        public IReadOnlyCollection<EntityKey> Asked { get; private set; } = [];

        public ImmutableHashSet<EntityKey> Stored(ManagedMethodBody method, IReadOnlyCollection<EntityKey> fields, Func<MethodInstanceModel, bool> keeps)
        {
            Asked = fields;
            return [.. fields.Intersect(stored)];
        }
    }

    private sealed class ClassStores(EntityKey[] stored) : IClassConstructorFieldStores
    {
        public ImmutableHashSet<EntityKey> StoredFirst(ManagedMethodBody classConstructor, IReadOnlyCollection<EntityKey> fields) =>
            [.. fields.Intersect(stored)];
    }

    // Derived's chain holds Holder; each other type's chain is itself.
    private sealed class Chains : IBaseTypeChainReader
    {
        public IEnumerable<EntityKey> Read(CliTypeIdentity type) =>
            type == DerivedType ? [Derived, Holder, ObjectType] : type == HolderType ? [Holder, ObjectType] : type == LonelyType ? [Lonely, ObjectType] : [ObjectType];
    }
}
