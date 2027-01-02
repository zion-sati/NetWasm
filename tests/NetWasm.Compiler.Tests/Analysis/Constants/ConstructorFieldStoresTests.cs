// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using Code = (NetWasm.Compiler.Core.CilOperation Operation, NetWasm.Compiler.Core.CilOperand? Operand);

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static NonNullTestSupport;

// Which fields a constructor sets before anything can read them, on validated bodies, including the shapes only
// hand-written IL has: a base type's field read, or the object passed on, before the base constructor runs.
public sealed class ConstructorFieldStoresTests
{
    private static readonly EntityKey OwnType = new(Assembly, 0x02000001);
    private static readonly EntityKey BaseType = new(Assembly, 0x02000002);
    private static readonly CliTypeIdentity Base = CliTypeIdentity.Named(Assembly, "Fixture", "Base", false);
    private static readonly FieldDefinitionModel Own = new(new(Assembly, 0x04000010), OwnType, "own", CliValueKind.ManagedReference, false);
    private static readonly FieldDefinitionModel Inherited =
        new(new(Assembly, 0x04000011), BaseType, "inherited", CliValueKind.ManagedReference, false);
    private static readonly FieldDefinitionModel Static = new(new(Assembly, 0x04000012), OwnType, "shared", CliValueKind.ManagedReference, true);
    private static readonly FieldDefinitionModel Other = new(new(Assembly, 0x04000013), BaseType, "other", CliValueKind.ManagedReference, true);
    private static readonly FieldDefinitionModel Count = new(new(Assembly, 0x04000014), OwnType, "count", CliValueKind.I4, true);
    private static readonly MethodInstanceModel Constructor = Method(1, returns: Void, isStatic: false, name: ".ctor");
    private static readonly MethodInstanceModel Chained = Method(2, returns: Void, isStatic: false, name: ".ctor");
    private static readonly MethodInstanceModel ClassConstructor = Method(3, returns: Void, name: ".cctor");
    private static readonly MethodInstanceModel Escape = Method(4, returns: Void, parameters: [Object]);
    private static readonly MethodInstanceModel Effect = Method(5, returns: Void);
    private static readonly MethodInstanceModel Unknown = Method(6, returns: Void, name: "Unresolved");
    private static readonly MethodInstanceModel BaseConstructor = OtherConstructor(Base, BaseType, 0x06000100);
    private static readonly MethodInstanceModel ObjectConstructor =
        OtherConstructor(Object, new(new AssemblyIdentity("System.Private.CoreLib"), 0x02000001), 0x06000101);

    [Fact]
    public void AFieldStoredAfterObjectsConstructorAndBeforeTheReturnIsSet() =>
        Assert.Equal([Own.Key], Stored([This(), Call(ObjectConstructor), This(), New(Owner), StoreOwn(), Ret()]));

    [Fact]
    public void ABaseConstructorThatMayShowTheObjectMayReadTheFieldsNotStoredYet()
    {
        Assert.Empty(Stored([This(), Call(BaseConstructor), This(), New(Owner), StoreOwn(), Ret()]));
        Assert.Equal([Own.Key], Stored([This(), Call(BaseConstructor), This(), New(Owner), StoreOwn(), Ret()], keeps: _ => true));
        // A C# field initializer's shape: the store runs before the base constructor.
        Assert.Equal([Own.Key], Stored([This(), New(Owner), StoreOwn(), This(), Call(BaseConstructor), Ret()]));
    }

    [Fact]
    public void ABaseTypesFieldIsSetOnceTheBaseConstructorReturns()
    {
        Assert.Equal([Inherited.Key], Stored([This(), Call(BaseConstructor), Ret()], Inherited));
        // Read, or the object handed on, or a return, before the base constructor ran.
        Assert.Empty(Stored([This(), LoadInherited(), Pop(), This(), Call(BaseConstructor), Ret()], Inherited));
        Assert.Empty(Stored([This(), Call(Escape), This(), Call(BaseConstructor), Ret()], Inherited));
        Assert.Empty(Stored([Ret()], Inherited));
    }

    [Fact]
    public void ALoadOfTheFieldBeforeItsStoreFailsIt()
    {
        Assert.Empty(Stored([This(), (CilOperation.LoadField, OwnOperand()), Pop(), This(), New(Owner), StoreOwn(), Ret()]));
        // Through a copy of this on the stack too, and after the store it reads what was stored.
        Assert.Empty(Stored([This(), Dup(), (CilOperation.LoadField, OwnOperand()), Pop(), New(Owner), StoreOwn(), Ret()]));
        Assert.Equal([Own.Key], Stored([This(), New(Owner), StoreOwn(), This(), (CilOperation.LoadField, OwnOperand()), Pop(), Ret()]));
    }

    [Fact]
    public void AStoreOnOnePathOnlyOrAfterTheObjectEscapedFails()
    {
        Assert.Empty(Stored([Arg(1), Branch(CilOperation.BranchIfTrue, 5), This(), New(Owner), StoreOwn(), Ret()], parameters: [Int32]));
        Assert.Empty(Stored([This(), Call(Escape), This(), New(Owner), StoreOwn(), Ret()]));
        // Stored into a field, its own included.
        Assert.Empty(Stored([This(), This(), StoreOwn(), This(), New(Owner), StoreOwn(), Ret()]));
        // Thrown, it reaches whatever catches it.
        Assert.Empty(Stored([Arg(1), Branch(CilOperation.BranchIfTrue, 4), This(), (CilOperation.Throw, null), This(), New(Owner),
            StoreOwn(), Ret()], parameters: [Int32]));
        // Either arm first: the arm that stores reaches the join before the one that does not, or after it.
        Assert.Empty(Stored([Arg(1), Branch(CilOperation.BranchIfTrue, 4), Nop(), Branch(CilOperation.Branch, 7), This(),
            New(Owner), StoreOwn(), Ret()], parameters: [Int32]));
        Assert.Empty(Stored([Arg(1), Branch(CilOperation.BranchIfFalse, 4), Nop(), Branch(CilOperation.Branch, 7), This(),
            New(Owner), StoreOwn(), Ret()], parameters: [Int32]));
        // Both paths store it, and a throw is no return.
        Assert.Equal([Own.Key], Stored([Arg(1), Branch(CilOperation.BranchIfTrue, 4), New(Owner), (CilOperation.Throw, null), This(),
            New(Owner), StoreOwn(), Ret()], parameters: [Int32]));
    }

    // A branch that compares two values pops both: the object under them is still the store's target.
    [Fact]
    public void AComparingBranchPopsBothValues() =>
        Assert.Equal([Own.Key], Stored([This(), Arg(1), Arg(1), Branch(CilOperation.BranchIfEqual, 4), New(Owner), StoreOwn(), Ret()],
            parameters: [Int32]));

    // With no fields to follow, nothing is read.
    [Fact]
    public void AConstructorWithNoFieldsToFollowIsNotRead() =>
        Assert.Empty(new InstanceConstructorFieldStores(new UnreadFlow()).Stored(Body(Constructor, [Ret()]), [], _ => null, _ => false));

    [Fact]
    public void ALocalHoldingTheObjectIsTheObject()
    {
        // An inlined constructor keeps its object in a local: a store through it stores, a load through it loads.
        Assert.Equal([Own.Key], Stored([This(), StoreLocal(0), LoadLocal(0), New(Owner), StoreOwn(), Ret()], locals: [Object]));
        Assert.Empty(Stored([This(), StoreLocal(0), LoadLocal(0), (CilOperation.LoadField, OwnOperand()), Pop(), This(), New(Owner),
            StoreOwn(), Ret()], locals: [Object]));
        // Stored through an address, as any instruction that takes the object may, it can be seen.
        Assert.Empty(Stored([(CilOperation.LoadLocalAddress, new CilOperand.Index(0)), This(),
            (CilOperation.StoreObject, new CilOperand.TypeIdentity(Object)), This(), New(Owner), StoreOwn(), Ret()], locals: [Object]));
        // Its address, or the local passed on, shows the object.
        Assert.Empty(Stored([This(), StoreLocal(0), (CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Pop(), This(), New(Owner),
            StoreOwn(), Ret()], locals: [Object]));
        Assert.Empty(Stored([This(), StoreLocal(0), LoadLocal(0), Call(Escape), This(), New(Owner), StoreOwn(), Ret()], locals: [Object]));
        // A local that holds the object on one edge only may hold it.
        Assert.Empty(Stored([Arg(1), Branch(CilOperation.BranchIfTrue, 4), This(), StoreLocal(0), LoadLocal(0), (CilOperation.LoadField,
            OwnOperand()), Pop(), This(), New(Owner), StoreOwn(), Ret()], parameters: [Int32], locals: [Object]));
    }

    [Fact]
    public void AHandlerMayFindTheObjectInALocalTheTryGaveIt()
    {
        CilExceptionRegion[] regions = [new(CilExceptionRegionKind.Catch, 2, 2, 4, 5, BaseType, null)];
        Code[] reads = [This(), StoreLocal(0), Call(Effect), Branch(CilOperation.Leave, 9), Pop(), LoadLocal(0),
            (CilOperation.LoadField, OwnOperand()), Pop(), Branch(CilOperation.Leave, 9), This(), New(Owner), StoreOwn(), Ret()];
        Assert.Empty(Stored(reads, locals: [Object], regions: regions));
        Code[] ignores = [This(), StoreLocal(0), Call(Effect), Branch(CilOperation.Leave, 9), Pop(), Nop(), Nop(), Nop(),
            Branch(CilOperation.Leave, 9), This(), New(Owner), StoreOwn(), Ret()];
        Assert.Equal([Own.Key], Stored(ignores, locals: [Object], regions: regions));
    }

    // A filter's first block starts knowing nothing too: a handler behind a filter reads the field the try's local holds
    // the object in.
    [Fact]
    public void AHandlerBehindAFilterMayFindTheObjectInALocal()
    {
        CilExceptionRegion[] regions = [new(CilExceptionRegionKind.Filter, 2, 2, 7, 5, null, 4)];
        Code[] reads = [This(), StoreLocal(0), Call(Effect), Branch(CilOperation.Leave, 12), Pop(), Int(1),
            (CilOperation.EndFilter, null), Pop(), LoadLocal(0), (CilOperation.LoadField, OwnOperand()), Pop(),
            Branch(CilOperation.Leave, 12), This(), New(Owner), StoreOwn(), Ret()];
        Assert.Empty(Stored(reads, locals: [Object], regions: regions));
    }

    // An instruction whose effect is not known may run code or hand on the object, wherever it sits in its block.
    [Fact]
    public void AnInstructionWithAnUnknownEffectShowsTheObject()
    {
        Assert.Empty(Stored([Call(Unknown), This(), New(Owner), StoreOwn(), Ret()]));
        // Last in its block, before a branch target, it leaves the height the next block starts with.
        Assert.Empty(Stored([Arg(1), Branch(CilOperation.BranchIfTrue, 3), Call(Unknown), This(), New(Owner), StoreOwn(), Ret()],
            parameters: [Int32]));
        Assert.Equal([Own.Key], Stored([This(), New(Owner), StoreOwn(), Call(Unknown), Ret()]));
    }

    [Fact]
    public void AChainedConstructorSetsWhatItSets()
    {
        Code[] code = [This(), Call(Chained), Ret()];
        Assert.Equal([Own.Key], Stored(code, chained: _ => [Own.Key]));
        Assert.Empty(Stored(code, chained: _ => null));
    }

    [Fact]
    public void AConstructorKeepsItsObjectWhereNothingCanSeeIt()
    {
        Assert.True(Keeps([This(), Call(ObjectConstructor), This(), New(Owner), StoreOwn(), Ret()]));
        Assert.False(Keeps([This(), Call(ObjectConstructor), This(), Call(Escape), Ret()]));
        Assert.False(Keeps([This(), Call(BaseConstructor), Ret()]));
        Assert.True(Keeps([This(), Call(BaseConstructor), Ret()], _ => true));
        Assert.False(Keeps([Null(), (CilOperation.StoreArgument, new CilOperand.Index(0)), Ret()]));
    }

    [Fact]
    public void AConstructorThatReplacesItsThisSetsNothing() =>
        Assert.Empty(Stored([Null(), (CilOperation.StoreArgument, new CilOperand.Index(0)), This(), New(Owner), StoreOwn(), Ret()]));

    [Fact]
    public void AClassConstructorSetsTheStaticsItStoresBeforeRunningOtherCode()
    {
        Assert.Equal([Static.Key], First([Int(0), NewArray(), StoreStatic(Static), Call(Effect), Ret()]));
        Assert.Empty(First([Call(Effect), Int(0), NewArray(), StoreStatic(Static), Ret()]));
        Assert.Empty(First([New(Owner), Pop(), Int(0), NewArray(), StoreStatic(Static), Ret()]));
        // Another type's static runs that type's class constructor first; the type's own do not.
        Assert.Empty(First([LoadStatic(Other), Pop(), Int(0), NewArray(), StoreStatic(Static), Ret()]));
        Assert.Equal([Static.Key], First([LoadStatic(Count), Pop(), Int(0), NewArray(), StoreStatic(Static), Ret()]));
        // Its own static loaded before its store.
        Assert.Empty(First([LoadStatic(Static), Pop(), Int(0), NewArray(), StoreStatic(Static), Ret()]));
        // An indirect call runs code no one can name before the store.
        Assert.Empty(First([Int(0), (CilOperation.ConvertNativeInt, new CilOperand.None()),
            (CilOperation.CallIndirect, new CilOperand.CallSite(new MethodSignatureModel(Void, []))),
            Int(0), NewArray(), StoreStatic(Static), Ret()]));
    }

    // A static stored on one path only is not set; one stored on both is.
    [Fact]
    public void AClassConstructorSetsAStaticOnlyWhereEveryPathStoresIt()
    {
        Assert.Empty(First([LoadStatic(Count), Branch(CilOperation.BranchIfTrue, 5), Int(0), NewArray(), StoreStatic(Static), Ret()]));
        Assert.Equal([Static.Key], First([LoadStatic(Count), Branch(CilOperation.BranchIfTrue, 6), Int(0), NewArray(), StoreStatic(Static),
            Ret(), Int(0), NewArray(), StoreStatic(Static), Ret()]));
    }

    // A handler starts with no static set: one that does not store the static loses it, one that does keeps it.
    [Fact]
    public void AClassConstructorsHandlerStartsWithNoStaticSet()
    {
        CilExceptionRegion[] skips = [new(CilExceptionRegionKind.Catch, 0, 4, 4, 2, BaseType, null)];
        Assert.Empty(First([Int(0), NewArray(), StoreStatic(Static), Branch(CilOperation.Leave, 6), Pop(), Branch(CilOperation.Leave, 6), Ret()],
            regions: skips));
        CilExceptionRegion[] stores = [new(CilExceptionRegionKind.Catch, 0, 4, 4, 5, BaseType, null)];
        Assert.Equal([Static.Key], First([Int(0), NewArray(), StoreStatic(Static), Branch(CilOperation.Leave, 9), Pop(), Int(0), NewArray(),
            StoreStatic(Static), Branch(CilOperation.Leave, 9), Ret()], regions: stores));
    }

    private static ImmutableHashSet<EntityKey> Stored(Code[] code, FieldDefinitionModel? field = null,
        Func<MethodInstanceModel, ImmutableHashSet<EntityKey>?>? chained = null, CliTypeIdentity[]? parameters = null,
        CliTypeIdentity[]? locals = null, CilExceptionRegion[]? regions = null, Func<MethodInstanceModel, bool>? keeps = null)
    {
        var constructor = parameters is null ? Constructor : Method(1, returns: Void, isStatic: false, name: ".ctor", parameters: parameters);
        return new InstanceConstructorFieldStores(InstanceFlow()).Stored(Body(constructor, code, locals, regions), [(field ?? Own).Key], chained ?? (_ => null), keeps ?? (_ => false));
    }

    private static bool Keeps(Code[] code, Func<MethodInstanceModel, bool>? keeps = null) =>
        new ConstructorObjectKeeping(InstanceFlow()).Keeps(Body(Constructor, code), keeps ?? (_ => false));

    private static ImmutableHashSet<EntityKey> First(Code[] code, CilExceptionRegion[]? regions = null) =>
        new ClassConstructorFieldStores(Walk(), new ClassConstructorStep(new OwnStaticFieldClassifier(new StaticFieldOwnerReader(FieldRepository())), new ConstructorFieldAccessRecorder(), new ConstructorEscapeRecorder(new UnsetFieldFailer()), new ConstructorCallReader())).StoredFirst(Body(ClassConstructor, code, regions: regions), [Static.Key]);

    private static InstanceConstructorFieldFlow InstanceFlow() => new(Walk(), new InstanceConstructorStepFactory(new BaseConstructedFieldReader(FieldRepository(), new Bases()), new ConstructorFieldAccessRecorder(), new ConstructorEscapeRecorder(new UnsetFieldFailer()), new ConstructorCallReader()));

    private static ConstructorFieldWalk Walk() =>
        new(new StackEffectResolver(new Calls()), new Calls(), new UnsetFieldFailer(), new ConstructorEscapeRecorder(new UnsetFieldFailer()));

    private static Fields FieldRepository() => new([Own, Inherited, Static, Other, Count]);

    private static MethodInstanceModel OtherConstructor(CliTypeIdentity type, EntityKey owner, int token)
    {
        var signature = new MethodSignatureModel(Void, []);
        return new(new MethodDefinitionModel(new(owner.Assembly, token), owner, ".ctor", false, signature, 1), type, [], signature);
    }

    private static Code This() => Arg(0);

    private static Code Nop() => (CilOperation.Nop, new CilOperand.None());

    private static CilOperand.FieldInstance OwnOperand() => new CilOperand.FieldInstance(new(Own, Owner, Object));

    private static Code StoreOwn() => (CilOperation.StoreField, OwnOperand());

    private static Code LoadInherited() => (CilOperation.LoadField, new CilOperand.FieldInstance(new(Inherited, Base, Object)));

    private static Code StoreStatic(FieldDefinitionModel field) =>
        (CilOperation.StoreStaticField, new CilOperand.FieldInstance(new(field, Owner, field.FieldType == CliValueKind.I4 ? Int32 : Object)));

    private static Code LoadStatic(FieldDefinitionModel field) =>
        (CilOperation.LoadStaticField, new CilOperand.FieldInstance(new(field, Owner, field.FieldType == CliValueKind.I4 ? Int32 : Object)));

    private static Code NewArray() => (CilOperation.NewArray, new CilOperand.TypeIdentity(Object));

    private sealed class UnreadFlow : IInstanceConstructorFieldFlow
    {
        public ConstructorFieldFlowResult Follow(ManagedMethodBody method, IReadOnlyCollection<EntityKey> fields,
            Func<MethodInstanceModel, ImmutableHashSet<EntityKey>?> chained, Func<MethodInstanceModel, bool> keeps) =>
            throw new InvalidOperationException("read");
    }

    private sealed class Bases : IBaseTypeChainReader
    {
        public IEnumerable<EntityKey> Read(CliTypeIdentity type) => [BaseType];
    }

    private sealed class Fields(FieldDefinitionModel[] fields) : IFieldRepository
    {
        public FieldDefinitionModel GetField(EntityKey key) => fields.Single(field => field.Key == key);
    }
}
