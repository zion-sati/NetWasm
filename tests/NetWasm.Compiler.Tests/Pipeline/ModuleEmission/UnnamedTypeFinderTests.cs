// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline.ModuleEmission;

namespace NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

public sealed class UnnamedTypeFinderTests
{
    private static readonly CliTypeIdentity Made = Named("Made");
    private static readonly CliTypeIdentity Tested = Named("Tested");
    private static readonly CliTypeIdentity Box = Named("Box`1");
    private static readonly CliTypeIdentity BoxOfMade = CliTypeIdentity.GenericInstantiation(Box, [Made]);
    private static readonly CliTypeIdentity BoxOfTested = CliTypeIdentity.GenericInstantiation(Box, [Tested]);

    [Fact]
    public void ClassesStructsAndInstantiationsTheProgramCannotMakeTheTypeObjectOfAreFoundInEveryDescriptorKind()
    {
        var found = Find(new([Made.CanonicalName, BoxOfMade.CanonicalName], []), new(
            [Type(Made, 1), Type(Tested, 2)],
            [new(BoxOfMade, 3, 1, 0, [], null), new(BoxOfTested, 4, 1, 0, [], null)],
            [new(Named("Point"), 5, 8, 0, [])],
            [new MetadataTypeDescriptorLayout(Box, 6)]));

        Assert.Equal([2, 4, 5, 6], found.Order());
    }

    // MakeGenericType with a definition the program names can make any of its instantiations' Type objects.
    [Fact]
    public void InstantiationsOfALookedUpDefinitionKeepTheirNames() =>
        Assert.Empty(Find(new([], [Box]), new([], [new(BoxOfTested, 4, 1, 0, [], null)], [], [])));

    // A shared array's Type object comes from its element's, and the rest are few.
    [Fact]
    public void ArraysTypeParametersAndPrimitivesKeepTheirNames() =>
        Assert.Empty(Find(new([], []), new([], [new(CliTypeIdentity.SzArray(Tested), 7, 1, 0, [], null)],
            [new(CliTypeIdentity.Primitive("i4", CliValueKind.I4), 8, 4, 0, [])],
            [new MetadataTypeDescriptorLayout(CliTypeIdentity.ScopedGenericParameter(Box.CanonicalName, method: false, 0), 9) { GenericParameterName = "T" }])));

    // Type.GetType by a name only the running program knows, or a listing of an assembly's types, can find every type.
    [Fact]
    public void AProgramThatCanMakeEveryTypeObjectKeepsEveryName() =>
        Assert.Empty(Find(null, new([Type(Tested, 2)], [], [], [])));

    [Fact]
    public void RejectsMissingInputs()
    {
        var finder = Finder(null);
        var (program, descriptors) = (ValidationTestData.Program(), new Descriptors([], [], [], []));

        Assert.Throws<ArgumentNullException>(() => finder.Find(null!, program, descriptors));
        Assert.Throws<ArgumentNullException>(() => finder.Find(EmissionFixtures.Snapshot, null!, descriptors));
        Assert.Throws<ArgumentNullException>(() => finder.Find(EmissionFixtures.Snapshot, program, null!));
    }

    private static ImmutableHashSet<int> Find(ProducibleTypeObjects? producible, Descriptors descriptors) =>
        Finder(producible).Find(EmissionFixtures.Snapshot, ValidationTestData.Program(), descriptors);

    private static UnnamedTypeFinder Finder(ProducibleTypeObjects? producible) => new(
        EmissionFixtures.Fake<ITypeObjectProducibilityAnalyzerFactory>((_, _) =>
            EmissionFixtures.Fake<ITypeObjectProducibilityAnalyzer>((_, _) => producible)),
        EmissionFixtures.Fake<ITypeIdentityResolverFactory>((_, _) =>
            EmissionFixtures.Fake<ITypeIdentityResolver>((_, arguments) => ((EntityKey)arguments[0]!).MetadataToken == 1 ? Made : Tested)));

    private static CliTypeIdentity Named(string name) => CliTypeIdentity.Named(EmissionFixtures.App, "App", name, isValueType: false);

    // The entity's token is its type ID, by which the identity resolver above tells the two classes apart.
    private static TypeDescriptorLayout Type(CliTypeIdentity type, int typeId) =>
        new(new EntityKey(EmissionFixtures.App, type.Equals(Made) ? 1 : 2), typeId, 0, 8, [], null);

    private sealed record Descriptors(
        ImmutableArray<TypeDescriptorLayout> TypeDescriptors,
        ImmutableArray<ConstructedTypeDescriptorLayout> ConstructedTypeDescriptors,
        ImmutableArray<ValueTypeDescriptorLayout> ValueTypeDescriptors,
        ImmutableArray<MetadataTypeDescriptorLayout> MetadataTypeDescriptors) : ITypeDescriptorSource;
}
