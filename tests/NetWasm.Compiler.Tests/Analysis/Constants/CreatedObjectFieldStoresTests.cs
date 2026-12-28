// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;
using Code = (NetWasm.Compiler.Core.CilOperation Operation, NetWasm.Compiler.Core.CilOperand? Operand);

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static NonNullTestSupport;

// Which fields of an object a method creates itself can be found unset, on validated bodies.
public sealed class CreatedObjectFieldStoresTests
{
    private static readonly EntityKey OwnType = new(Assembly, 0x02000001);
    private static readonly EntityKey BaseType = new(Assembly, 0x02000002);
    private static readonly CliTypeIdentity Base = CliTypeIdentity.Named(Assembly, "Fixture", "Base", false);
    private static readonly FieldDefinitionModel Own = new(new(Assembly, 0x04000010), OwnType, "own", CliValueKind.ManagedReference, false);
    private static readonly FieldDefinitionModel Inherited = new(new(Assembly, 0x04000011), BaseType, "inherited", CliValueKind.ManagedReference, false);
    private static readonly MethodInstanceModel Constructor = Method(2, returns: Void, isStatic: false, name: ".ctor");
    private static readonly MethodInstanceModel Escape = Method(4, returns: Void, parameters: [Object]);

    [Fact]
    public void AFieldStoredBeforeTheObjectIsSeenIsSet()
    {
        Assert.Equal([Own.Key], Stored([Create(Owner), StoreLocal(0), LoadLocal(0), New(Owner), StoreOwn(), LoadLocal(0), Ret()]));
        Assert.Equal([Own.Key], Stored([Create(Owner), Dup(), New(Owner), StoreOwn(), Ret()]));
    }

    // Returned, passed on, or read before the store.
    [Fact]
    public void AFieldThatCanBeFoundUnsetIsNot()
    {
        Assert.Empty(Stored([Create(Owner), Ret()]));
        Assert.Empty(Stored([Create(Owner), StoreLocal(0), LoadLocal(0), Call(Escape), LoadLocal(0), New(Owner), StoreOwn(), LoadLocal(0), Ret()]));
        Assert.Empty(Stored([Create(Owner), StoreLocal(0), LoadLocal(0), LoadOwn(), Pop(), LoadLocal(0), New(Owner), StoreOwn(), LoadLocal(0), Ret()]));
        // The base type's field, which the method never stores.
        Assert.Equal([Own.Key], Stored([Create(Owner), Dup(), New(Owner), StoreOwn(), Ret()], [Own.Key, Inherited.Key]));
    }

    // An object nobody gets shows nothing, nor does a method's path that creates none.
    [Fact]
    public void APathWithoutTheObjectFailsNothing()
    {
        Assert.Equal([Own.Key], Stored([Create(Owner), Pop(), Null(), Ret()]));
        Assert.Equal([Own.Key], Stored(
        [
            Arg(1), Branch(CilOperation.BranchIfFalse, 7), Create(Owner), Dup(), New(Owner), StoreOwn(), Ret(), Null(), Ret(),
        ]));
        Assert.Equal([Own.Key], Stored(
        [
            Null(), StoreLocal(0), Arg(1), Branch(CilOperation.BranchIfFalse, 9), Create(Owner), StoreLocal(0), LoadLocal(0), New(Owner), StoreOwn(),
            LoadLocal(0), Ret(),
        ]));
    }

    // The second object's store does not set the first's field, whichever local it is in.
    [Fact]
    public void AStoreThroughOneObjectSetsNothingInAnother() =>
        Assert.Empty(Stored(
        [
            Create(Owner), StoreLocal(0), Create(Owner), StoreLocal(1), LoadLocal(1), New(Owner), StoreOwn(), LoadLocal(0), Ret(),
        ]));

    // Each time round makes an object, whose field is set before the next.
    [Fact]
    public void AnObjectMadeInALoopIsSetWhereEachIsSet() =>
        Assert.Equal([Own.Key], Stored(
        [
            Create(Owner), StoreLocal(0), LoadLocal(0), New(Owner), StoreOwn(), Arg(1), Branch(CilOperation.BranchIfTrue, 0), LoadLocal(0), Ret(),
        ]));

    // The constructor called on it is read by itself, so the call sets what the constructor's type declares, unless the
    // constructor shows the object before the method has stored the rest.
    [Fact]
    public void AConstructorCalledOnTheObjectSetsItsTypesFields()
    {
        Code[] code = [Create(Owner), StoreLocal(0), LoadLocal(0), Call(Constructor), LoadLocal(0), Ret()];
        Assert.Equal([Own.Key], Stored(code));
        var other = Constructor with { DeclaringType = Base };
        Code[] partial = [Create(Owner), StoreLocal(0), LoadLocal(0), Call(other), LoadLocal(0), New(Owner), StoreOwn(), LoadLocal(0), Ret()];
        EntityKey[] both = [Own.Key, Inherited.Key];
        Assert.True(Stored(partial, both, keeps: _ => true).SetEquals(both));
        Assert.Equal([Inherited.Key], Stored(partial, both, keeps: _ => false));
    }

    // A handler can run with the object half made.
    [Fact]
    public void AHandlerFindsTheObjectWithNoFieldSet()
    {
        CilExceptionRegion[] regions = [new(CilExceptionRegionKind.Catch, 0, 6, 6, 2, new EntityKey(Assembly, 0x02000003), null)];
        Code[] code =
        [
            Create(Owner), StoreLocal(0), LoadLocal(0), New(Owner), StoreOwn(), Branch(CilOperation.Leave, 8),
            Pop(), Branch(CilOperation.Leave, 8), LoadLocal(0), Ret(),
        ];
        Assert.Empty(Stored(code, regions: regions));
    }

    [Fact]
    public void NoFieldsAreNotWalkedFor() =>
        Assert.Empty(new CreatedObjectFieldStores(new Unwalked(), Steps()).Stored(Body(Creating, [Null(), Ret()]), [], static _ => true));

    [Fact]
    public void AMissingArgumentFails()
    {
        var stores = new CreatedObjectFieldStores(new Unwalked(), Steps());
        var body = Body(Creating, [Null(), Ret()]);
        Assert.Throws<ArgumentNullException>(() => stores.Stored(null!, [], static _ => true));
        Assert.Throws<ArgumentNullException>(() => stores.Stored(body, null!, static _ => true));
        Assert.Throws<ArgumentNullException>(() => stores.Stored(body, [], null!));
        Assert.Throws<ArgumentNullException>(() => Steps().Create(null!, static _ => true));
        Assert.Throws<ArgumentNullException>(() => Steps().Create([], null!));
    }

    private static readonly MethodInstanceModel Creating = Method(1, returns: Object, parameters: [Object, Int32]);

    private static ImmutableHashSet<EntityKey> Stored(Code[] code, EntityKey[]? fields = null, Func<MethodInstanceModel, bool>? keeps = null,
        CilExceptionRegion[]? regions = null) =>
        new CreatedObjectFieldStores(new ConstructorFieldWalk(new StackEffectResolver(new Calls()), new Calls(), new UnsetFieldFailer(),
            new ConstructorEscapeRecorder(new UnsetFieldFailer())), Steps())
            .Stored(Body(Creating, code, [Object, Object], regions), fields ?? [Own.Key], keeps ?? (static _ => false));

    private static CreatedObjectStepFactory Steps()
    {
        var escapes = new ConstructorEscapeRecorder(new UnsetFieldFailer());
        var constructed = new BaseConstructedFieldReader(new Fields([Own, Inherited]), new Chains());
        return new(new InstanceConstructorStepFactory(constructed, new ConstructorFieldAccessRecorder(), escapes, new ConstructorCallReader()), constructed, escapes);
    }

    private static Code StoreOwn() => (CilOperation.StoreField, new CilOperand.FieldInstance(new(Own, Owner, Object)));

    private static Code LoadOwn() => (CilOperation.LoadField, new CilOperand.FieldInstance(new(Own, Owner, Object)));

    // Owner's chain holds Base.
    private sealed class Chains : IBaseTypeChainReader
    {
        public IEnumerable<EntityKey> Read(CliTypeIdentity type) => type == Owner ? [OwnType, BaseType] : [BaseType];
    }

    private sealed class Fields(FieldDefinitionModel[] fields) : IFieldRepository
    {
        public FieldDefinitionModel GetField(EntityKey key) => fields.Single(field => field.Key == key);
    }

    private sealed class Unwalked : IConstructorFieldWalk
    {
        public ConstructorFieldFlowResult Walk(NetWasm.Compiler.ControlFlow.ManagedMethodBody method, IReadOnlyCollection<EntityKey> fields,
            IConstructorInstructionStep step, bool hasObject) => throw new InvalidOperationException("walked");
    }
}
