// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.TypeFacts;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.TypeFacts.TypeFactTestKit;

namespace NetWasm.Compiler.Tests.Analysis.TypeFacts;

public sealed class TypeTestDeciderTests
{
    private static readonly CliTypeIdentity Animal = Class("Animal"), Dog = Class("Dog"), Car = Class("Car"), Lone = Class("Lone"),
        Walks = Class("IWalks"), Runs = Class("IRuns"), Castable = Class("Castable"), Array = Class("Array"),
        Answered = Class("IAnswered");
    private static readonly CliTypeIdentity Dogs = CliTypeIdentity.SzArray(Dog), Cars = CliTypeIdentity.SzArray(Car);
    private static readonly CliTypeIdentity GetsDog = Generic("Func", Dog), GetsCar = Generic("Func", Car), BoxOfDog = Generic("Box", Dog), BoxOfCar = Generic("Box", Car);

    [Fact]
    public void AValueAssignableToTheTargetAlwaysPasses()
    {
        Assert.Equal(TypeTestAnswer.Always, Bound(Dog, Animal));
        Assert.Equal(TypeTestAnswer.Always, Exact(Dog, Animal));
        Assert.Equal(TypeTestAnswer.Always, Bound(Dog, Walks));
        Assert.Equal(TypeTestAnswer.Always, Exact(Int, NullableInt));
        Assert.Equal(TypeTestAnswer.Always, Bound(Walks, Walks));
        Assert.Equal(TypeTestAnswer.Always, Bound(Runs, Anything));
        Assert.Equal(TypeTestAnswer.Always, Bound(Dogs, Array));
    }

    // An object cast to IRuns by its own answer need not answer for IWalks, which IRuns extends; an exact class implements both.
    [Fact]
    public void AnInterfaceSaysNothingOfTheInterfacesItExtends() =>
        Assert.Equal(TypeTestAnswer.Unknown, Bound(Runs, Walks));

    // The object may be there by its own answer, and the test may ask what its class implements.
    [Fact]
    public void AnInterfaceSaysNothingOfAnObjectThatAnswersForIt()
    {
        Assert.Equal(TypeTestAnswer.Unknown, Bound(Answered, Answered));
        Assert.Equal(TypeTestAnswer.Always, Bound(Answered, Anything));
    }

    [Fact]
    public void AnExactClassPassesNothingItIsNotAssignableTo()
    {
        Assert.Equal(TypeTestAnswer.Never, Exact(Animal, Dog));
        Assert.Equal(TypeTestAnswer.Never, Exact(Animal, Walks));
        Assert.Equal(TypeTestAnswer.Never, Exact(Int, Text));
        Assert.Equal(TypeTestAnswer.Never, Exact(Castable, Dog));
    }

    [Fact]
    public void AnObjectThatAnswersForInterfacesIsAsked()
    {
        Assert.Equal(TypeTestAnswer.Unknown, Exact(Castable, Walks));
        Assert.Equal(TypeTestAnswer.Unknown, Bound(Walks, Castable));
    }

    [Fact]
    public void ABoundRulesOutOnlyWhatNoClassCanBe()
    {
        Assert.Equal(TypeTestAnswer.Never, Bound(Dog, Car));
        Assert.Equal(TypeTestAnswer.Unknown, Bound(Animal, Dog));
        Assert.Equal(TypeTestAnswer.Unknown, Bound(Animal, Walks));
        Assert.Equal(TypeTestAnswer.Never, Bound(Walks, Lone));
        Assert.Equal(TypeTestAnswer.Never, Bound(Walks, Int));
        Assert.Equal(TypeTestAnswer.Unknown, Bound(Runs, Lone));
        Assert.Equal(TypeTestAnswer.Unknown, Bound(Walks, Car));
        Assert.Equal(TypeTestAnswer.Never, Bound(Dog, Int));
        Assert.Equal(TypeTestAnswer.Never, Bound(BoxOfDog, BoxOfCar));
    }

    [Fact]
    public void ArraysAreComparedWithClassesOnly()
    {
        Assert.Equal(TypeTestAnswer.Unknown, Bound(Dogs, Cars));
        Assert.Equal(TypeTestAnswer.Unknown, Bound(Dogs, CliTypeIdentity.Array(Dog, 2)));
        Assert.Equal(TypeTestAnswer.Never, Bound(Dogs, Car));
        Assert.Equal(TypeTestAnswer.Never, Bound(Car, Dogs));
        Assert.Equal(TypeTestAnswer.Unknown, Bound(Array, Dogs));
    }

    [Fact]
    public void ADelegateMayBeTwoInstantiationsOfItsType()
    {
        Assert.Equal(TypeTestAnswer.Unknown, Bound(GetsDog, GetsCar));
        Assert.Equal(TypeTestAnswer.Never, Bound(GetsDog, BoxOfDog));
        Assert.Equal(TypeTestAnswer.Never, Bound(GetsDog, Car));
        Assert.Equal(TypeTestAnswer.Never, Bound(Car, GetsDog));
    }

    [Fact]
    public void OpenAndSharedTypesDecideNothing()
    {
        var open = CliTypeIdentity.GenericParameter(method: false, 0);
        var shared = CliTypeIdentity.SzArray(CliTypeIdentity.Named(Library, "System", "SharedArrayElement", isValueType: false));

        Assert.Equal(TypeTestAnswer.Unknown, Bound(open, Car));
        Assert.Equal(TypeTestAnswer.Unknown, Bound(Car, open));
        Assert.Equal(TypeTestAnswer.Unknown, Bound(shared, Car));
        Assert.Equal(TypeTestAnswer.Unknown, Bound(Car, shared));
    }

    [Fact]
    public void ItsServicesAndTargetAreRequired()
    {
        var relations = new Relations();
        var definitions = new Definitions();
        var nullables = new Nullables();
        var sole = new SoleRuntimeTypeClassifier(definitions);
        var castables = new Castables();

        Assert.Throws<ArgumentNullException>(() => new TypeTestDecider(null!, definitions, nullables, sole, castables));
        Assert.Throws<ArgumentNullException>(() => new TypeTestDecider(relations, null!, nullables, sole, castables));
        Assert.Throws<ArgumentNullException>(() => new TypeTestDecider(relations, definitions, null!, sole, castables));
        Assert.Throws<ArgumentNullException>(() => new TypeTestDecider(relations, definitions, nullables, null!, castables));
        Assert.Throws<ArgumentNullException>(() => new TypeTestDecider(relations, definitions, nullables, sole, null!));
        Assert.Throws<ArgumentNullException>(() => Bound(Dog, null!));
    }

    private static TypeTestAnswer Bound(CliTypeIdentity type, CliTypeIdentity target) => Decide(new(type, IsExact: false), target);

    private static TypeTestAnswer Exact(CliTypeIdentity type, CliTypeIdentity target) => Decide(new(type, IsExact: true), target);

    // Dog is an Animal and walks, IRuns extends IWalks, Lone is sealed and runs, and arrays derive from Array.
    private static TypeTestAnswer Decide(TypeFact fact, CliTypeIdentity target)
    {
        var definitions = new Definitions(("IWalks", Interface), ("IRuns", Interface), ("IAnswered", Interface), ("Lone", Sealed), ("Castable", Sealed),
            ("Func", Variant(CliGenericVariance.Covariant)), ("Box", static definition => definition with { GenericParameterVariances = [CliGenericVariance.Invariant] }));
        return new TypeTestDecider(
            new Relations((Dog, Animal), (Dog, Walks), (Runs, Walks), (Runs, Anything), (Answered, Anything), (Lone, Runs), (Dogs, Array), (Cars, Array)),
            definitions, new Nullables(), new SoleRuntimeTypeClassifier(definitions), new Castables()).Decide(fact, target);
    }

    private sealed class Castables : IDynamicCastableClassifier
    {
        public bool IsCastable(CliTypeIdentity type) => type == Castable || type == Answered;
    }
}
