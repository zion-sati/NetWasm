// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.IntrinsicTypeRoots;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.IntrinsicTypeRoots;

public sealed class ArrayRootContributorTests
{
    private static readonly CliTypeIdentity Matrix = CliTypeIdentity.Array(RootShapes.Color, 2);

    // Value types named by token or as a type argument, and the elements of the program's own arrays of the shape.
    [Fact]
    public void CreatedArraysAreOfNamedValueTypesAndTheProgramsOwnElements()
    {
        var generic = CliTypeIdentity.GenericInstantiation(RootShapes.Named("List", false), [RootShapes.Integer]);
        var creation = new Creation();
        var roots = RootShapes.Contribute(new CreatedArrayRootContributor(creation), RootShapes.Sources(
            new(CreateArrays: true, CreateRectangularArrays: true),
            types: [RootShapes.Array(RootShapes.Color), RootShapes.Array(RootShapes.Node), Matrix],
            handles: [RootShapes.Point, RootShapes.Point, RootShapes.Node, generic]));

        Assert.Equal(["Point i4 Color", "Point i4 Color ranks 2 3"], creation.Asked);
        Assert.Equal([RootShapes.Point], roots.RuntimeTypes);
        Assert.Equal([RootShapes.Array(RootShapes.Point)], roots.AllocatedTypes);
    }

    [Fact]
    public void CreationWithLowerBoundsAddsRankOne()
    {
        var creation = new Creation();
        RootShapes.Contribute(new CreatedArrayRootContributor(creation), RootShapes.Sources(new(CreateBoundedArrays: true), types: [Matrix]));

        Assert.Equal(["Color ranks 1 2 3"], creation.Asked);
    }

    // The shapes created are allocated; those a type is only made of are not.
    [Theory]
    [InlineData(true, false, false, "0", "0")]
    [InlineData(false, true, false, "2 3", "2 3")]
    [InlineData(true, true, true, "0 1 2 3", "0 1 2 3")]
    [InlineData(false, false, false, "", "")]
    public void SharedShapesFollowWhatIsCreated(bool vectors, bool rectangular, bool bounded, string runtime, string allocated)
    {
        var roots = RootShapes.Contribute(new SharedArrayRootContributor(new Shapes()), RootShapes.Sources(
            new(CreateArrays: vectors, CreateRectangularArrays: rectangular, CreateBoundedArrays: bounded, CreateSharedArrays: true)));

        Assert.Equal((runtime, allocated), (Ranks(roots.RuntimeTypes), Ranks(roots.AllocatedTypes)));
    }

    [Theory]
    [InlineData(true, false, "0")]
    [InlineData(false, true, "1 2 3")]
    public void ATypeMadeOfAnArrayAllocatesNothing(bool vector, bool ranked, string runtime)
    {
        var roots = RootShapes.Contribute(new SharedArrayRootContributor(new Shapes()),
            RootShapes.Sources(new(CreateArrays: true, MakeVectorTypes: vector, MakeRankedTypes: ranked)));

        Assert.Equal((runtime, ""), (Ranks(roots.RuntimeTypes), Ranks(roots.AllocatedTypes)));
    }

    [Fact]
    public void AnElementReadIsBoxedAsItsUnderlyingType()
    {
        var nullable = RootShapes.Named("Nullable", true);
        var contributor = new BoxedElementRootContributor(new GivenNullables((nullable, RootShapes.Point)));

        var roots = RootShapes.Contribute(contributor, RootShapes.Sources(new(BoxArrayElements: true), types:
        [
            RootShapes.Array(nullable), Matrix, RootShapes.Array(RootShapes.Node), RootShapes.Integer,
            RootShapes.Array(CliTypeIdentity.UnmanagedPointer(RootShapes.Integer)),
        ]));

        Assert.Equal([RootShapes.Point, RootShapes.Color], roots.RuntimeTypes);
        Assert.Equal(roots.RuntimeTypes, roots.AllocatedTypes);
    }

    [Fact]
    public void ANullablesUnderlyingTypeIsKept()
    {
        var nullable = RootShapes.Named("Nullable", true);
        var roots = RootShapes.Contribute(new NullableUnderlyingRootContributor(new GivenNullables((nullable, RootShapes.Point))),
            RootShapes.Sources(new(InspectNullable: true), types: [nullable, RootShapes.Color]));

        Assert.Equal([RootShapes.Point], roots.RuntimeTypes);
        Assert.Empty(roots.AllocatedTypes);
    }

    private static string Ranks(IEnumerable<CliTypeIdentity> shapes) =>
        string.Join(' ', shapes.Select(static shape => shape.Shape == CliTypeShape.SzArray ? 0 : shape.ArrayRank));

    private sealed class Shapes : ISharedArrayShapeResolver
    {
        public CliTypeIdentity Resolve(int rank) =>
            rank == 0 ? RootShapes.Array(RootShapes.Node) : CliTypeIdentity.Array(RootShapes.Node, rank);
    }

    // Answers every creation with a Point array, recording the elements and ranks asked of it.
    private sealed class Creation : IArrayCreationRootPlanner
    {
        internal List<string> Asked { get; } = [];

        public RuntimeIntrinsicTypeRootPlan Plan(ImmutableArray<CliTypeIdentity> elementSeeds)
        {
            Asked.Add(string.Join(' ', elementSeeds.Select(static seed => seed.CanonicalName.Split('.', ':')[^1])));
            return new([RootShapes.Point], [RootShapes.Array(RootShapes.Point)]);
        }

        public RuntimeIntrinsicTypeRootPlan Plan(ImmutableArray<CliTypeIdentity> elementSeeds, ImmutableArray<int> ranks)
        {
            var plan = Plan(elementSeeds);
            Asked[^1] += " ranks " + string.Join(' ', ranks);
            return plan;
        }
    }
}
