// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.IntrinsicTypeRoots;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.IntrinsicTypeRoots;

public sealed class ObjectRootContributorTests
{
    private static readonly CliTypeIdentity Parameter = CliTypeIdentity.GenericParameter(false, 0);
    private static readonly CliTypeIdentity Nullable = RootShapes.Named("Nullable", true);
    private static readonly CliTypeIdentity ListOfInteger =
        CliTypeIdentity.GenericInstantiation(RootShapes.Named("List", false), [RootShapes.Integer]);

    [Fact]
    public void ClassInitializersAreThoseOfClosedNamedHandlesAndObjects()
    {
        var roots = RootShapes.Contribute(new ClassInitializerRootContributor(), RootShapes.Sources(new(RunClassConstructors: true),
            handles:
            [
                RootShapes.Node, ListOfInteger, RootShapes.Integer, RootShapes.Array(RootShapes.Node),
                CliTypeIdentity.GenericInstantiation(RootShapes.Named("List", false), [Parameter]),
            ],
            allocated: [RootShapes.Point, RootShapes.Node, RootShapes.Text, RootShapes.Array(RootShapes.Point)]));

        Assert.Equal([RootShapes.Node, ListOfInteger, RootShapes.Point], roots.InitializedTypes);
    }

    [Theory]
    [InlineData("class", true)]
    [InlineData("interface", false)]
    [InlineData("abstract", false)]
    [InlineData("byref-like", false)]
    [InlineData("open", false)]
    public void AnObjectIsCreatedOnlyOfATypeThatHasInstances(string kind, bool created)
    {
        var definition = RootShapes.Definition("Node", false) with
        {
            IsInterface = kind == "interface",
            IsAbstract = kind == "abstract",
            IsByRefLike = kind == "byref-like",
            GenericArity = kind == "open" ? 1 : 0,
        };

        var roots = Uninitialized([RootShapes.Node], [], (RootShapes.Node, definition));

        Assert.Equal(created ? [RootShapes.Node] : [], roots.UninitializedObjectTypes);
    }

    // Nullable<T> creates T; a generic instantiation's definition has parameters; other shapes have no such object.
    [Fact]
    public void ObjectsComeFromHandlesAndAllocatedTypes()
    {
        var roots = Uninitialized(
            [
                Nullable, RootShapes.Integer, RootShapes.Text, CliTypeIdentity.FromStackKind(CliValueKind.Void),
                RootShapes.Array(RootShapes.Node), CliTypeIdentity.GenericInstantiation(RootShapes.Named("List", false), [Parameter]),
            ],
            [ListOfInteger],
            (RootShapes.Point, RootShapes.Definition("Point", true)),
            (ListOfInteger, RootShapes.Definition("List", false) with { GenericArity = 1 }));

        Assert.Equal([RootShapes.Point, RootShapes.Integer, ListOfInteger], roots.UninitializedObjectTypes);
    }

    [Fact]
    public void MarshalledStructuresAreNamedOrAllocatedInCanonicalOrder()
    {
        var formatted = RootShapes.Named("Formatted", false);
        var automatic = RootShapes.Named("Automatic", false);
        var contract = RootShapes.Named("Contract", false);
        var finder = new StructMarshallingTypeFinder(new GivenDefinitions(
            (formatted, RootShapes.Definition("Formatted", false) with { LayoutKind = CliTypeLayoutKind.Sequential }),
            (automatic, RootShapes.Definition("Automatic", false)),
            (contract, RootShapes.Definition("Contract", false) with { IsInterface = true, LayoutKind = CliTypeLayoutKind.Sequential })));

        var types = finder.Find(RootShapes.Sources(new(MarshalStructures: true),
            handles: [RootShapes.Point, RootShapes.Node, ListOfInteger, CliTypeIdentity.FromStackKind(CliValueKind.Void)],
            allocated: [RootShapes.Point, formatted, automatic, contract, RootShapes.Integer, RootShapes.Array(RootShapes.Point), Parameter]));

        Assert.Equal(
            new[] { RootShapes.Point, RootShapes.Node, formatted, RootShapes.Integer }
                .OrderBy(static type => type.CanonicalName, StringComparer.Ordinal),
            types);
        Assert.Throws<ArgumentNullException>(() => finder.Find(null!));
    }

    [Fact]
    public void WhatTheirFieldsReachIsMarshalledAndCreated()
    {
        var embedded = RootShapes.Named("Embedded", false);
        var closure = new Closure(new([embedded], [embedded], [RootShapes.Point]) { EnumArrayElements = [RootShapes.Color] });
        var arrays = new RecordedArrays();

        var roots = RootShapes.Contribute(new StructMarshallingRootContributor(new Structures(), closure, arrays, new Marshallers()),
            RootShapes.Sources(new(MarshalStructures: true)));

        Assert.Equal([RootShapes.Node], closure.Asked);
        Assert.Equal([RootShapes.Node, embedded], roots.StructMarshallingTypes);
        Assert.Equal([embedded, RootShapes.Point], roots.UninitializedObjectTypes);
        Assert.Equal([RootShapes.Point, RootShapes.Color], arrays.Elements);
        Assert.Equal([RootShapes.Point], roots.AllocatedTypes);
    }

    // Only a program that converts a delegate field creates its type's marshaller, and only a type native code can call has one.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ADelegateFieldsMarshallerIsCreatedWhereTheProgramConvertsOne(bool converts)
    {
        var closure = new Closure(new([], [], []) { Delegates = [Marshallers.Callback, RootShapes.Node] });

        var roots = RootShapes.Contribute(
            new StructMarshallingRootContributor(new Structures(), closure, new RecordedArrays(), new Marshallers()),
            RootShapes.Sources(new(AllocateUninitialized: converts, MarshalStructures: true)));

        Assert.Equal(converts ? [Marshallers.Marshaller] : [], roots.UninitializedObjectTypes);
    }

    private static RuntimeIntrinsicTypeRoots Uninitialized(
        CliTypeIdentity[] handles, CliTypeIdentity[] allocated, params (CliTypeIdentity, TypeDefinitionModel)[] definitions) =>
        RootShapes.Contribute(
            new UninitializedObjectRootContributor(new GivenNullables((Nullable, RootShapes.Point)), new GivenDefinitions(definitions)),
            RootShapes.Sources(new(AllocateUninitialized: true), handles: handles, allocated: allocated));

    // One delegate type has a marshaller.
    private sealed class Marshallers : INativeDelegateMarshallerResolver
    {
        internal static readonly CliTypeIdentity Callback = RootShapes.Named("Callback", false);
        internal static readonly CliTypeIdentity Marshaller = RootShapes.Named("Marshaller", false);

        public CliTypeIdentity? Resolve(CliTypeIdentity delegateType) => delegateType.Equals(Callback) ? Marshaller : null;
    }

    private sealed class Structures : IStructMarshallingTypeFinder
    {
        public ImmutableArray<CliTypeIdentity> Find(IntrinsicRootSources sources) => [RootShapes.Node];
    }

    private sealed class Closure(StructureMarshallingReach reach) : IStructureMarshallingClosure
    {
        internal CliTypeIdentity[] Asked { get; private set; } = [];

        public StructureMarshallingReach Reach(IEnumerable<CliTypeIdentity> types)
        {
            Asked = [.. types];
            return reach;
        }
    }
}
