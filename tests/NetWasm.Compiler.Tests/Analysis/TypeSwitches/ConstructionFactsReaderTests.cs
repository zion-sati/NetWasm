// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using static NetWasm.Compiler.Tests.Analysis.TypeSwitches.TypeSwitchFoldTestSupport;

namespace NetWasm.Compiler.Tests.Analysis.TypeSwitches;

public sealed class ConstructionFactsReaderTests
{
    private static readonly CliTypeIdentity Definition = Named("Box`1");
    private static readonly CliTypeIdentity Other = Named("Other`1");
    private static readonly CliTypeIdentity Pair = Named("Pair`2");
    private static readonly CliTypeIdentity T = CliTypeIdentity.GenericParameter(method: false, 0);
    private static readonly CliTypeIdentity U = CliTypeIdentity.GenericParameter(method: false, 1);

    private readonly World _world = new();

    [Fact]
    public void ADefinitionWithoutFactsIsAlone()
    {
        var facts = Read(Definition);

        Assert.Equal([Definition], facts.Definitions);
        Assert.Empty(facts.Types);
    }

    // Its base type, interfaces and declaring type, over its own parameters.
    [Fact]
    public void TheTypesItsFactsNameAreRead()
    {
        _world.Bases[Closed(Definition, T)] = Named("Base");
        _world.Interfaces[Closed(Definition, T)] = [Named("IPlain"), Closed(Other, T)];
        _world.Declaring[Definition] = Named("Outer");

        var facts = Read(Definition);

        Assert.Equal([Definition, Other], facts.Definitions);
        Assert.Equal([Named("Base"), Named("IPlain"), Named("Outer")], facts.Types);
    }

    // The definition a fact names is read in turn, over as many parameters as it has.
    [Fact]
    public void TheFactsOfADefinitionInAFactAreRead()
    {
        _world.Arity[Pair] = 2;
        _world.Bases[Closed(Definition, T)] = Closed(Pair, T, Named("X"));
        _world.Bases[Closed(Pair, T, U)] = Closed(Other, U);
        _world.Interfaces[Closed(Other, T)] = [Named("ILast")];

        var facts = Read(Definition);

        Assert.Equal([Definition, Pair, Other], facts.Definitions);
        Assert.Equal([Named("X"), Named("ILast")], facts.Types);
    }

    // An array's, a pointer's and an instantiation's parts are types a fact read can make; a type parameter is an argument
    // the lookup was given.
    [Fact]
    public void ThePartsOfAFactAreRead()
    {
        _world.Bases[Closed(Definition, T)] = Closed(Other, CliTypeIdentity.SzArray(Closed(Pair, T, CliTypeIdentity.SzArray(Named("X")))));

        var facts = Read(Definition);

        Assert.Equal([Definition, Other, Pair], facts.Definitions);
        Assert.Equal([Named("X")], facts.Types);
    }

    // class Box<T> : Other<Box<Box<T>>>: every instantiation has a larger one in its base type.
    [Fact]
    public void ADefinitionThatNamesLargerInstantiationsOfItselfEnds()
    {
        _world.Bases[Closed(Definition, T)] = Closed(Other, Closed(Definition, Closed(Definition, T)));
        _world.Bases[Closed(Other, T)] = Named("Base");
        _world.Interfaces[Closed(Other, T)] = [Named("Base")];

        var facts = Read(Definition);

        Assert.Equal([Definition, Other], facts.Definitions);
        Assert.Equal([Named("Base")], facts.Types);
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new ConstructionFactsReader(null!, _world, _world, _world));
        Assert.Throws<ArgumentNullException>(() => new ConstructionFactsReader(_world, null!, _world, _world));
        Assert.Throws<ArgumentNullException>(() => new ConstructionFactsReader(_world, _world, null!, _world));
        Assert.Throws<ArgumentNullException>(() => new ConstructionFactsReader(_world, _world, _world, null!));
        Assert.Throws<ArgumentNullException>(() => Read(null!));
    }

    private ConstructionFacts Read(CliTypeIdentity definition) =>
        new ConstructionFactsReader(_world, _world, _world, _world).Read(definition);

    private static CliTypeIdentity Closed(CliTypeIdentity definition, params CliTypeIdentity[] arguments) =>
        CliTypeIdentity.GenericInstantiation(definition, [.. arguments]);

    // Every definition has one parameter unless Arity says otherwise.
    private sealed class World : IBaseTypeResolver, IImplementedInterfaceResolver, ITypeDefinitionResolver, ITypeIdentityResolver
    {
        private readonly List<CliTypeIdentity> _keys = [];

        internal Dictionary<CliTypeIdentity, CliTypeIdentity> Bases { get; } = [];

        internal Dictionary<CliTypeIdentity, ImmutableArray<CliTypeIdentity>> Interfaces { get; } = [];

        internal Dictionary<CliTypeIdentity, CliTypeIdentity> Declaring { get; } = [];

        internal Dictionary<CliTypeIdentity, int> Arity { get; } = [];

        public CliTypeIdentity? Resolve(CliTypeIdentity type) => Bases.GetValueOrDefault(type);

        public ImmutableArray<CliTypeIdentity> GetInterfaces(CliTypeIdentity type) => Interfaces.GetValueOrDefault(type, []);

        public CliTypeIdentity GetTypeIdentity(EntityKey type) => _keys[type.MetadataToken];

        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) =>
            new(new(identity.Assembly!.Value, 1), "Fixture", "Type", false, [], [])
            {
                GenericArity = Arity.GetValueOrDefault(identity, 1),
                DeclaringType = Declaring.TryGetValue(identity, out var declaring) ? Key(declaring) : null,
            };

        private EntityKey Key(CliTypeIdentity type)
        {
            _keys.Add(type);
            return new(type.Assembly!.Value, _keys.Count - 1);
        }
    }
}
