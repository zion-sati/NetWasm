// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.InterfaceMembers;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using static NetWasm.Compiler.Tests.Analysis.InterfaceMembers.InterfaceMemberFixtures;

namespace NetWasm.Compiler.Tests.Analysis.InterfaceMembers;

public sealed class ExplicitImplementationFinderTests
{
    private static readonly CliTypeIdentity Type = Named("Type");
    private static readonly CliTypeIdentity Contract = Named("Contract");
    private readonly MethodInstanceModel _body = Method(30, Type);

    private static MethodInstanceModel? Find(
        MethodInstanceModel declaration, bool variant, bool converts, params MethodImplementationInstanceModel[] mappings) =>
        new ExplicitImplementationFinder(new Mappings(mappings), new Relationships(converts), new SettingBinder())
            .Find(Type, declaration, variant);

    [Fact]
    public void FindsTheBodyForTheInterfaceExactlyWithTheCallsMethodArguments()
    {
        var declaration = Method(20, Contract, parameter: Int) with { MethodArguments = [Long] };

        var found = Find(declaration, variant: false, converts: false, new MethodImplementationInstanceModel(_body, Method(20, Contract, parameter: Int)));

        Assert.Equal(_body.Definition.Key, found!.Definition.Key);
        Assert.Equal([Long], found.MethodArguments);
    }

    [Fact]
    public void TheFirstMappingThatMatchesDecides()
    {
        var declaration = Method(20, Contract);

        var found = Find(declaration, variant: false, converts: false,
            new MethodImplementationInstanceModel(Method(31, Type), Method(21, Contract)), new MethodImplementationInstanceModel(_body, declaration), new MethodImplementationInstanceModel(Method(32, Type), declaration));

        Assert.Equal(_body.Definition.Key, found!.Definition.Key);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AMappingOfAnotherMethodIsNone(bool variant) =>
        Assert.Null(Find(Method(20, Contract), variant, converts: true, new MethodImplementationInstanceModel(_body, Method(21, Contract))));

    [Fact]
    public void AMappingOnAnotherInstanceIsNotExact() =>
        Assert.Null(Find(Method(20, Contract), variant: false, converts: true, new MethodImplementationInstanceModel(_body, Method(20, Named("Other")))));

    // A generic interface instantiated so that two of its overloads coincide has them told apart by their signatures.
    [Fact]
    public void AMappingWithAnotherSignatureIsNotExact()
    {
        var declaration = Method(20, Contract, returns: Int, parameter: Int);

        Assert.Null(Find(declaration, variant: false, converts: false, new MethodImplementationInstanceModel(_body, Method(20, Contract, returns: Long, parameter: Int))));
        Assert.Null(Find(declaration, variant: false, converts: false, new MethodImplementationInstanceModel(_body, Method(20, Contract, returns: Int, parameter: Long))));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AVariantMappingIsOneWhoseInterfaceConverts(bool converts)
    {
        var found = Find(Method(20, Contract), variant: true, converts, new MethodImplementationInstanceModel(_body, Method(20, Named("Derived"))));

        Assert.Equal(converts ? _body.Definition.Key : null, found?.Definition.Key);
    }

    [Fact]
    public void RejectsMissingCollaborators()
    {
        var mappings = new Mappings([]);
        var relationships = new Relationships(false);

        Assert.Throws<ArgumentNullException>(() => new ExplicitImplementationFinder(null!, relationships, new SettingBinder()));
        Assert.Throws<ArgumentNullException>(() => new ExplicitImplementationFinder(mappings, null!, new SettingBinder()));
        Assert.Throws<ArgumentNullException>(() => new ExplicitImplementationFinder(mappings, relationships, null!));
    }

    private sealed class Mappings(MethodImplementationInstanceModel[] mappings) : IMethodImplementationResolver
    {
        public ImmutableArray<MethodImplementationInstanceModel> GetMethodImplementations(CliTypeIdentity type) =>
            type.Equals(Type) ? [.. mappings] : [];
    }

    private sealed class Relationships(bool converts) : ITypeRelationshipClassifier
    {
        public TypeRelationship Classify(CliTypeIdentity candidate, CliTypeIdentity target) => new(converts
            ? TypeRelationshipCharacteristics.Hierarchy | TypeRelationshipCharacteristics.GenericVariance
            : TypeRelationshipCharacteristics.None);
    }
}
