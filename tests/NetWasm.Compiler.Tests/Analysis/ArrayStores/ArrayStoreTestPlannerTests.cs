// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ArrayStores;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.ArrayStores;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

namespace NetWasm.Compiler.Tests.Analysis.ArrayStores;

public sealed class ArrayStoreTestPlannerTests
{
    private static readonly CliTypeIdentity Node = Type("Node");
    private static readonly CliTypeIdentity Leaf = Type("Leaf");
    private static readonly CliTypeIdentity Point = Type("Point", isValueType: true);

    [Fact]
    public void AnArrayHoldsTheOtherTypesAssignableToItsElementType()
    {
        var test = Assert.Single(Planner().Plan([Array(Node), Node, Leaf, Point, Array(Leaf)]));

        Assert.Equal(Node, test.ElementType);
        Assert.Equal([Leaf], test.StoredTypes);
    }

    // object[] takes every reference, a store into Point[] stores no reference, and Node[] alone holds its own type only.
    [Fact]
    public void ArraysThatNeedNoListHaveNone()
    {
        var anything = CliTypeIdentity.Primitive("object", CliValueKind.ManagedReference, isValueType: false);

        Assert.Empty(Planner().Plan([Array(anything), Array(Point), Array(Node), Node]));
        Assert.Empty(Planner().Plan([]));
    }

    [Fact]
    public void MissingInputsAreRefused()
    {
        var relationships = Relationships;
        Assert.Throws<ArgumentNullException>("relationships", () => new ArrayStoreTestPlanner(null!, UnboundedTypeRelationshipKeys.Instance));
        Assert.Throws<ArgumentNullException>("relationshipKeys", () => new ArrayStoreTestPlanner(relationships, null!));
        Assert.Throws<ArgumentNullException>("allocatedTypes", () => Planner().Plan(null!));
    }

    private static ArrayStoreTestPlanner Planner() => new(Relationships, UnboundedTypeRelationshipKeys.Instance);

    // A Leaf is a Node, and a value type passes for one here, which no array of references holds.
    private static ITypeRelationshipClassifier Relationships => EmissionFixtures.Fake<ITypeRelationshipClassifier>((_, arguments) =>
        Equals(arguments[1], Node) && (Equals(arguments[0], Leaf) || Equals(arguments[0], Point) || Equals(arguments[0], Node))
            ? new TypeRelationship(TypeRelationshipCharacteristics.Hierarchy)
            : default(TypeRelationship));

    private static CliTypeIdentity Type(string name, bool isValueType = false) =>
        CliTypeIdentity.Named(EmissionFixtures.App, "", name, isValueType);

    private static CliTypeIdentity Array(CliTypeIdentity element) => CliTypeIdentity.SzArray(element);
}
