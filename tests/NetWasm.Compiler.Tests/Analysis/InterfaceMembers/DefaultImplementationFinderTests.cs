// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.InterfaceMembers;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.InterfaceMembers.InterfaceMemberFixtures;

namespace NetWasm.Compiler.Tests.Analysis.InterfaceMembers;

public sealed class DefaultImplementationFinderTests
{
    private static readonly CliTypeIdentity Type = Named("Type");
    private static readonly CliTypeIdentity Contract = Named("Contract");
    private static readonly CliTypeIdentity Left = Named("Left");
    private static readonly CliTypeIdentity Right = Named("Right");
    private static readonly CliTypeIdentity Bottom = Named("Bottom");
    private static readonly CliTypeIdentity OfInt = CliTypeIdentity.GenericInstantiation(Contract, [Int]);
    private static readonly CliTypeIdentity OfLong = CliTypeIdentity.GenericInstantiation(Contract, [Long]);
    private static readonly CliTypeIdentity OfOther = CliTypeIdentity.GenericInstantiation(Contract, [Named("Other")]);
    private static readonly MethodInstanceModel LeftBody = Method(31, Left);
    private static readonly MethodInstanceModel RightBody = Method(32, Right);
    private static readonly MethodInstanceModel BottomBody = Method(33, Bottom);

    private static DefaultImplementationFinder Finder(ExplicitBodies bodies, Maps maps, Conversions conversions, Bases? bases = null) =>
        new(bodies, maps, bases ?? new Bases(), conversions, new SettingBinder());

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnInterfacesOwnBodyIsADefaultAndAnAbstractMethodHasNone(bool isAbstract)
    {
        var declaration = Method(20, Contract, isAbstract);

        var found = Finder(new ExplicitBodies(), new Maps((Type, [Contract])), new Conversions()).Find(Type, declaration);

        Assert.Same(isAbstract ? null : declaration, found);
    }

    // An array's generic interfaces are in no map.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnInterfaceTheTypeDoesNotListStillGivesItsOwnBody(bool isAbstract)
    {
        var declaration = Method(20, Contract, isAbstract);

        Assert.Same(isAbstract ? null : declaration, Finder(new ExplicitBodies(), new Maps(), new Conversions()).Find(Type, declaration));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ADerivedInterfacesBodyIsMoreSpecificWhicheverComesFirst(bool derivedFirst)
    {
        var finder = Finder(new ExplicitBodies((Left, false, LeftBody)),
            new Maps((Type, derivedFirst ? [Left, Contract] : [Contract, Left])), new Conversions((Left, Contract)));

        Assert.Same(LeftBody, finder.Find(Type, Method(20, Contract)));
    }

    [Fact]
    public void TwoUnrelatedExactBodiesAreNone()
    {
        var finder = Finder(new ExplicitBodies((Left, false, LeftBody), (Right, false, RightBody)),
            new Maps((Type, [Left, Right, Contract])), new Conversions((Left, Contract), (Right, Contract)));

        Assert.Null(finder.Find(Type, Method(20, Contract)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OneMoreSpecificThanBothDecidesBetweenThem(bool last)
    {
        var finder = Finder(new ExplicitBodies((Left, false, LeftBody), (Right, false, RightBody), (Bottom, false, BottomBody)),
            new Maps((Type, last ? [Left, Right, Bottom] : [Bottom, Left, Right])), new Conversions((Bottom, Left), (Bottom, Right)));

        Assert.Same(BottomBody, finder.Find(Type, Method(20, Contract, isAbstract: true)));
    }

    // A body on the interface called comes before any on one that converts to it.
    [Fact]
    public void AnExactBodyComesBeforeAVariantOne()
    {
        var declaration = Method(20, OfInt);
        var finder = Finder(new ExplicitBodies((Left, true, LeftBody)), new Maps((Type, [Left, OfLong, OfInt])),
            new Conversions((OfLong, OfInt), (Left, OfLong)));

        Assert.Same(declaration, finder.Find(Type, declaration));
    }

    [Fact]
    public void AVariantInterfacesOwnBodyRunsWithItsOwnTypeArguments()
    {
        var finder = Finder(new ExplicitBodies(), new Maps((Type, [OfOther, OfLong])), new Conversions((OfLong, OfInt)));

        var found = finder.Find(Type, Method(20, OfInt) with { MethodArguments = [Long] });

        Assert.Equal((OfLong, Long), (found!.DeclaringType, Assert.Single(found.MethodArguments)));
    }

    // Two instances of one interface tie even where one converts to the other, and the first of a tie runs.
    [Fact]
    public void TheFirstOfTheVariantBodiesRuns()
    {
        var finder = Finder(new ExplicitBodies(), new Maps((Type, [OfLong, OfOther])),
            new Conversions((OfLong, OfInt), (OfOther, OfInt), (OfOther, OfLong)));

        Assert.Equal(OfLong, finder.Find(Type, Method(20, OfInt))!.DeclaringType);
    }

    // A more specific interface takes the place of the one it derives from, so it still comes before what followed that one.
    [Fact]
    public void AMoreSpecificVariantBodyTakesThePlaceOfTheOneItDerivesFrom()
    {
        var finder = Finder(new ExplicitBodies((Left, true, LeftBody)), new Maps((Type, [OfLong, OfOther, Left])),
            new Conversions((OfLong, OfInt), (OfOther, OfInt), (Left, OfLong)));

        Assert.Same(LeftBody, finder.Find(Type, Method(20, OfInt)));
    }

    [Fact]
    public void AnAbstractMethodsVariantInterfacesGiveNoBodyOfTheirOwn()
    {
        var finder = Finder(new ExplicitBodies(), new Maps((Type, [OfLong])), new Conversions((OfLong, OfInt)));

        Assert.Null(finder.Find(Type, Method(20, OfInt, isAbstract: true)));
    }

    // What a type adds to its base type's interfaces comes before them.
    [Fact]
    public void TheTypesOwnInterfacesComeBeforeItsBases()
    {
        var derived = Named("Derived");
        var finder = Finder(new ExplicitBodies(), new Maps((Type, [OfLong]), (derived, [OfLong, OfOther])),
            new Conversions((OfLong, OfInt), (OfOther, OfInt)), new Bases((derived, Type)));

        Assert.Equal(OfOther, finder.Find(derived, Method(20, OfInt))!.DeclaringType);
    }

    [Fact]
    public void RejectsMissingCollaborators()
    {
        var (bodies, maps, bases, conversions, binder) = (new ExplicitBodies(), new Maps(), new Bases(), new Conversions(), new SettingBinder());

        Assert.Throws<ArgumentNullException>(() => new DefaultImplementationFinder(null!, maps, bases, conversions, binder));
        Assert.Throws<ArgumentNullException>(() => new DefaultImplementationFinder(bodies, null!, bases, conversions, binder));
        Assert.Throws<ArgumentNullException>(() => new DefaultImplementationFinder(bodies, maps, null!, conversions, binder));
        Assert.Throws<ArgumentNullException>(() => new DefaultImplementationFinder(bodies, maps, bases, null!, binder));
        Assert.Throws<ArgumentNullException>(() => new DefaultImplementationFinder(bodies, maps, bases, conversions, null!));
    }
}
