// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.FreshObjects;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.FreshObjects;

using static FreshObjectFixtures;
using static ObjectReplacementFixtures;

public sealed class FreshObjectCreatorTests
{
    private static readonly MethodInstanceModel Subject = Constructor(1, Int32, Reference);

    // Every constructor leaves the stores given, or is not read.
    private sealed class Constructors(ImmutableArray<ConstructorFieldStore>? stores) : IConstructorFieldStoreReader
    {
        public ImmutableArray<ConstructorFieldStore>? Read(MethodInstanceModel constructor) => stores;
    }

    private static ConstructorFieldStore Stored(FieldInstanceModel field, int? argument, CilInstruction? constant = null) =>
        new(field.Definition.Key, field.FieldType, argument, constant);

    private static CilInstruction Creation(MethodInstanceModel? constructor = null) => new(20, 21, CilOperation.NewObject,
        constructor is null ? new CilOperand.None() : new CilOperand.MethodInstance(constructor));

    private static string Create(FreshObjectState state, ImmutableArray<ConstructorFieldStore>? stores, IFreshFieldValueReader? values = null,
        MethodInstanceModel? constructor = null) =>
        new FreshObjectCreator(new OperandMethodResolver(), new Constructors(stores), NoFinalizers, values ?? new FakeFieldValues(), new FreshObjectDropper())
            .Create(Method(), state, Creation(constructor ?? Subject)).Text();

    [Fact]
    public void ItsFieldsHoldWhatTheConstructorStored()
    {
        var seven = new CilInstruction(0, 1, CilOperation.LoadInt32, new CilOperand.ConstantI4(7));

        Assert.Equal("9 o20 o20{1:l3,2:7,3:?}", Create(State(Number(9), Local(3), null),
            [Stored(First, 0), Stored(Second, null, seven), Stored(Link, 1)]));
        // The last store wins.
        Assert.Equal("o20 o20{1:7}", Create(State(Local(3), null), [Stored(First, 0), Stored(First, null, seven)]));
        Assert.Equal("o20 o20{}", Create(State(), []));
        // Neither an argument nor a constant.
        Assert.Equal("o20 o20{1:?}", Create(State(), [Stored(First, null)]));
    }

    [Fact]
    public void AnObjectItStoresIsKnownThroughIt()
    {
        Assert.Equal("o20 o5{1:0} o20{3:o5}", Create(State(Zero, Object(5)).With(5, (FirstKey, Zero)), [Stored(Link, 1)]));
        // One the constructor takes and does not store.
        Assert.Equal("o20 l0=o5 o5{} o20{}", Create(State(Zero, Object(5)).In(5, (false, 0)).With(5), []));
        // One the field does not keep, and another store did.
        Assert.Equal("o20 o20{1:?}", Create(State(Zero, Object(5)).With(5), [Stored(First, 1)], new FakeFieldValues(Object(5))));
        Assert.Equal("o20 o20{1:?,3:?}", Create(State(Zero, Object(5)).With(5), [Stored(Link, 1), Stored(First, 1)], new KeepsReferences()));
    }

    private sealed class KeepsReferences : IFreshFieldValueReader
    {
        public FreshValue? Read(CilMethodBody body, CliTypeIdentity type, FreshValue? value) =>
            type.StackKind == CliValueKind.ManagedReference ? value : null;
    }

    // The one the same newobj made before, which a slot, a field and an argument still hold.
    [Fact]
    public void TheObjectItMadeBeforeIsLetGo() =>
        Assert.Equal("? o20 o7{3:?} o20{1:0,3:?}", Create(
            State(Object(20), Zero, Object(20)).In(20, (false, 0)).With(20, (FirstKey, Number(3))).With(7, (LinkKey, Object(20))),
            [Stored(First, 0), Stored(Link, 1)]));

    [Fact]
    public void AConstructorThatDoesMoreLeavesNothingKnown()
    {
        Assert.Equal("? l1=o6 o6{}", Create(State(Zero, Object(5)).In(6, (false, 1)).With(5).With(6), null));
        // One that is not resolved may take any of the stack.
        var creator = new FreshObjectCreator(new OperandMethodResolver(), new Constructors([]), NoFinalizers, new FakeFieldValues(), new FreshObjectDropper());
        Assert.Equal("? o6{}", creator.Create(Method(), State(Object(5), Zero).With(5).With(6), Creation()).Text());
    }

    private static readonly FakeFinalizers NoFinalizers = new();

    // Desktop .NET keeps an object with a finalizer alive up to its last read, so its reads stay.
    [Fact]
    public void AnObjectWithAFinalizerIsNotFollowed()
    {
        var creator = new FreshObjectCreator(new OperandMethodResolver(), new Constructors([]), new FakeFinalizers(Subject.DeclaringType),
            new FakeFieldValues(), new FreshObjectDropper());

        Assert.Equal("?", creator.Create(Method(), State(), Creation(Subject)).Text());
    }

    // A string, a delegate's or an array's object is not made of fields, a struct is not one, and an open type's are not known.
    [Fact]
    public void OnlyAClosedClassIsFollowed()
    {
        Assert.Equal("?", Create(State(), [], constructor: ObjectReplacementFixtures.Method(1, ".ctor", false, Point)));
        Assert.Equal("?", Create(State(), [], constructor: ObjectReplacementFixtures.Method(1, ".ctor", false,
            CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false))));
        Assert.Equal("?", Create(State(), [], constructor: ObjectReplacementFixtures.Method(1, ".ctor", false,
            CliTypeIdentity.GenericInstantiation(Pair, [CliTypeIdentity.GenericParameter(false, 0)]))));
        Assert.Equal("?", Create(State(), [], constructor: Constructor(1, CliTypeIdentity.GenericParameter(false, 0))));
        Assert.Equal("o20 o20{}", Create(State(), [], constructor: ObjectReplacementFixtures.Method(1, ".ctor", false,
            CliTypeIdentity.GenericInstantiation(Pair, [Int32]))));
    }

    [Fact]
    public void TheFirstObjectGoesOnceAsManyAreFollowedAsAStateKeeps()
    {
        var full = Enumerable.Range(30, FreshObjectCreator.MaximumObjects).Aggregate(State(), static (state, site) => state.With(site));

        var created = new FreshObjectCreator(new OperandMethodResolver(), new Constructors([]), NoFinalizers, new FakeFieldValues(), new FreshObjectDropper())
            .Create(Method(), full, Creation(Subject));

        Assert.Equal(FreshObjectCreator.MaximumObjects, created.Objects.Count);
        Assert.False(created.Objects.ContainsKey(30));
        Assert.True(created.Objects.ContainsKey(31) && created.Objects.ContainsKey(20));
    }

    [Fact]
    public void MissingArgumentsAreRefused()
    {
        var (calls, constructors, values, dropper) = (new OperandMethodResolver(), new Constructors([]), new FakeFieldValues(), new FreshObjectDropper());
        Assert.Throws<ArgumentNullException>(() => new FreshObjectCreator(null!, constructors, NoFinalizers, values, dropper));
        Assert.Throws<ArgumentNullException>(() => new FreshObjectCreator(calls, null!, NoFinalizers, values, dropper));
        Assert.Throws<ArgumentNullException>(() => new FreshObjectCreator(calls, constructors, null!, values, dropper));
        Assert.Throws<ArgumentNullException>(() => new FreshObjectCreator(calls, constructors, NoFinalizers, null!, dropper));
        Assert.Throws<ArgumentNullException>(() => new FreshObjectCreator(calls, constructors, NoFinalizers, values, null!));
        var creator = new FreshObjectCreator(calls, constructors, NoFinalizers, values, dropper);
        Assert.Throws<ArgumentNullException>(() => creator.Create(null!, State(), Creation()));
        Assert.Throws<ArgumentNullException>(() => creator.Create(Method(), null!, Creation()));
        Assert.Throws<ArgumentNullException>(() => creator.Create(Method(), State(), null!));
    }
}
