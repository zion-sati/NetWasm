// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis;

// Cat and Dog are Animals, and Animals are walkers. An Animal's list is a list of walkers. A car is none of them.
public sealed class RetypedReferenceClassifierTests
{
    private static readonly AssemblyIdentity Assembly = new("Retyped");
    private static readonly CliTypeIdentity Object = Named("Object");
    private static readonly CliTypeIdentity Walker = Named("Walker");
    private static readonly CliTypeIdentity Animal = Named("Animal");
    private static readonly CliTypeIdentity Cat = Named("Cat");
    private static readonly CliTypeIdentity Dog = Named("Dog");
    private static readonly CliTypeIdentity Car = Named("Car");
    private static readonly CliTypeIdentity Animals = Named("Animals");
    private static readonly CliTypeIdentity Walkers = Named("Walkers");
    private static readonly Dictionary<CliTypeIdentity, CliTypeIdentity[]> Wider = new()
    {
        [Animal] = [Walker],
        [Cat] = [Animal, Walker],
        [Dog] = [Animal, Walker],
        [Animals] = [Walkers],
    };

    // A field's type and all it is assignable to without a cast, but nothing every field of the address is, and no class the
    // field's object is only known to be by a cast.
    [Fact]
    public void ATypeOneFieldIsAssignableToAndAnotherIsNotIsDoubted()
    {
        var world = new World { Shared = { ["Both"] = [Address(Animal, Car)] } };

        Assert.Equal([Animal, Walker, Car], Doubted(world, World.Type("Both")));
    }

    [Fact]
    public void ATypeEveryFieldIsAssignableToIsNot()
    {
        var world = new World { Shared = { ["Both"] = [Address(Cat, Dog)] } };

        Assert.Equal([Cat, Dog], Doubted(world, World.Type("Both")));
    }

    // A variant conversion needs no cast either.
    [Fact]
    public void AVariantInstantiationIsDoubtedWithTheOneItConvertsFrom()
    {
        var world = new World { Shared = { ["Both"] = [Address(Object, Animals)] } };

        Assert.Equal([Animals, Walkers], Doubted(world, World.Type("Both")));
    }

    // Fields of one type, an address of its own, and types that place nothing or can't be.
    [Fact]
    public void TheseTypesDoubtNothing()
    {
        var world = new World
        {
            Shared =
            {
                ["Same"] = [new([Reference(Cat), Reference(Cat)], Cat)],
                ["Sequential"] = [Address(Animal, Car)],
                ["Generic"] = [Address(Animal, Car)],
            },
        };

        Assert.Empty(Doubted(world, World.Type("Same"), World.Type("Sequential") with { LayoutKind = CliTypeLayoutKind.Sequential },
            World.Type("Generic") with { GenericArity = 1 }, World.Type("Unplaced")));
        Assert.Equal(["Same", "Unplaced"], world.Read);
    }

    // The declarations are read when a type is first asked for, and each type is compared once.
    [Fact]
    public void TheDeclarationsAreReadOnceAndLate()
    {
        var world = new World { Shared = { ["Both"] = [Address(Animal, Car)] } };
        var classifier = Classifier(world, World.Type("Both"));
        Assert.Empty(world.Read);

        Assert.True(classifier.MayHoldAnother(Walker));
        var asked = world.Asked;
        Assert.True(classifier.MayHoldAnother(Walker));

        Assert.Equal(["Both"], world.Read);
        Assert.Equal(asked, world.Asked);
    }

    [Fact]
    public void EveryPartIsRequired()
    {
        var world = new World();

        Assert.Throws<ArgumentNullException>("identities", () => new RetypedReferenceClassifier([], null!, world, world));
        Assert.Throws<ArgumentNullException>("placedReferences", () => new RetypedReferenceClassifier([], world, null!, world));
        Assert.Throws<ArgumentNullException>("relationships", () => new RetypedReferenceClassifier([], world, world, null!));
        Assert.Throws<ArgumentNullException>("declared", () => Classifier(world).MayHoldAnother(null!));
    }

    private static CliTypeIdentity[] Doubted(World world, params TypeDefinitionModel[] declared)
    {
        var classifier = Classifier(world, declared);
        return [.. new[] { Object, Animal, Walker, Cat, Dog, Car, Animals, Walkers }.Where(classifier.MayHoldAnother)];
    }

    private static RetypedReferenceClassifier Classifier(World world, params TypeDefinitionModel[] declared) => new([.. declared], world, world, world);

    private static SharedReferenceAddress Address(params CliTypeIdentity[] types) => new([.. types.Select(Reference)], null);

    private static PlacedReference Reference(CliTypeIdentity type) =>
        new(new(new(Assembly, 0x04000001), new(Assembly, 0x02000001), "Held", type, isStatic: false), Car, type);

    private static CliTypeIdentity Named(string name) => CliTypeIdentity.Named(Assembly, "Tests", name, isValueType: false);

    private sealed class World : IPlacedReferenceReader, ITypeIdentityResolver, ITypeRelationshipClassifier
    {
        private static readonly List<string> Names = [];

        public Dictionary<string, SharedReferenceAddress[]> Shared { get; } = [];
        public List<string> Read { get; } = [];
        public int Asked { get; private set; }

        public static TypeDefinitionModel Type(string name)
        {
            lock (Names)
            {
                if (!Names.Contains(name)) Names.Add(name);
                return new(new(Assembly, 0x02000001 + Names.IndexOf(name)), "Tests", name, true, [], []) { LayoutKind = CliTypeLayoutKind.Explicit };
            }
        }

        ImmutableArray<SharedReferenceAddress> IPlacedReferenceReader.Read(CliTypeIdentity type)
        {
            var name = type.FullName!.Split('.')[^1];
            Read.Add(name);
            return Shared.TryGetValue(name, out var shared) ? [.. shared]
                : throw new CompilerException(new(DiagnosticCode.UnsupportedMetadata, "no layout"));
        }

        public CliTypeIdentity GetTypeIdentity(EntityKey key)
        {
            lock (Names) return Named(Names[(key.MetadataToken & 0xff) - 1]);
        }

        public TypeRelationship Classify(CliTypeIdentity candidate, CliTypeIdentity target)
        {
            Asked++;
            return new(candidate.Equals(target) || target.Equals(Object) ? TypeRelationshipCharacteristics.Hierarchy
                : !Wider.TryGetValue(candidate, out var wider) || !wider.Contains(target) ? TypeRelationshipCharacteristics.None
                : target.Equals(Walkers) ? TypeRelationshipCharacteristics.GenericVariance : TypeRelationshipCharacteristics.Hierarchy);
        }
    }
}
