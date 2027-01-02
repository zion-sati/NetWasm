// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class AddedTypeRelationReaderTests : IDisposable
{
    // The fields' types are the instantiations the program may have registered.
    private readonly LoadedFields _program = new("""
        using System.Collections;
        using System.Collections.Generic;

        public class Shape { }
        public sealed class Square : Shape { }
        public interface INamed { }
        public interface IMarked<T> { }
        public interface IMaker<in A, out R> { }
        public class Known : INamed { }

        public class Plain { }
        public class Items : IEnumerable<Square>
        {
            IEnumerator<Square> IEnumerable<Square>.GetEnumerator() => null;
            IEnumerator IEnumerable.GetEnumerator() => null;
        }
        public class Numbers : IEnumerable<int>
        {
            IEnumerator<int> IEnumerable<int>.GetEnumerator() => null;
            IEnumerator IEnumerable.GetEnumerator() => null;
        }
        public class Order : IComparer<Shape> { public int Compare(Shape one, Shape other) => 0; }
        public class Maker : IMaker<Shape, Square> { }
        public class Marked : IMarked<Square> { }
        public class Child : Known { }
        public interface ILater { }
        public class Later : ILater { }
        public interface ILaterOrder<in T> { }

        public class Early : IMarked<int>, System.IComparable<object> { public int CompareTo(object other) => 0; }

        public class Registered
        {
            public IEnumerable<object> Objects; public IEnumerable<Shape> Shapes; public IEnumerable<Square> Squares; public IEnumerable<int> Integers;
            public IComparer<Square> SquareOrder; public IComparer<object> ObjectOrder;
            public IMaker<Square, Shape> Wider; public IMaker<object, Shape> Unfit;
            public IMarked<Square> Marks; public IMarked<Shape> OtherMarks; public INamed Named;
        }
        """);

    [Theory]
    [InlineData("Plain", "")]
    [InlineData("Items", "Objects, Shapes, Squares")]
    // A value converts to no object without a box, so its instantiation is no other's.
    [InlineData("Numbers", "Integers")]
    // Contravariance: what orders shapes orders squares, though Square is sealed.
    [InlineData("Order", "SquareOrder")]
    [InlineData("Maker", "Wider")]
    [InlineData("Marked", "Marks")]
    // Its base type's.
    [InlineData("Child", "Named")]
    public void ATypeConvertsToWhatTheFullCompileSays(string added, string expected)
    {
        var type = Assert.Single(Read(listed: false, [added]));

        Assert.Equal(expected, string.Join(", ", Names(type.AssignableTypeIds)));
        Assert.Empty(type.ImplementedInterfaceTypeIds);
    }

    [Fact]
    public void AProgramThatListsInterfacesIsToldWhichATypeDeclares()
    {
        var types = Read(listed: true, ["Marked", "Child"]);

        Assert.Equal([["Marks"], ["Named"]], types.Select(type => Names(type.ImplementedInterfaceTypeIds)));
        Assert.Equal([["Marks"], ["Named"]], types.Select(type => Names(type.AssignableTypeIds)));
    }

    [Fact]
    public void OneItCannotListIsAnObstacle()
    {
        Assert.False(Find(listed: true, [], "Marked").Holds(out _, out var obstacle));
        Assert.Equal($"the program can list a type's interfaces and does not have {Field("Marks")}", obstacle);
        // Without the list, no code tests for a type the program does not have.
        Assert.True(Find(listed: false, [], "Marked").Holds(out var types, out _));
        Assert.Empty(Assert.Single(types.Types).AssignableTypeIds);
    }

    // Nothing named the interface before, or it takes less than the one the object has.
    [Fact]
    public void AnObjectOfTheProgramConvertsToAnAddedInterface()
    {
        var marked = Field("Marks");
        var integers = CliTypeIdentity.GenericInstantiation(marked.ElementType!, [CliTypeIdentity.FromStackKind(CliValueKind.I4)]);
        var comparable = CliTypeIdentity.GenericInstantiation(Identity(_program.Metadata.Types.Single(static type => type.FullName == "System.IComparable`1")), [Type("Square")]);
        AddedType[] added = [Instantiation(integers, 90), Instantiation(comparable, 91), Added("ILater") with { Layout = new(92, 8, []) }];

        // Its type may only be asked for, or only be made.
        Func<UnitProgramFacts, UnitProgramFacts>[] programs =
        [
            program => program with { RuntimeTypes = [Type("Early"), Type("Known")], AllocatedTypes = [Type("Early"), Type("Order")] },
            program => program with { RuntimeTypes = [Type("Early")] },
            program => program with { AllocatedTypes = [Type("Early")] },
        ];
        Assert.All(programs, program =>
            Assert.Equal([(100, "90, 91")], Relate(added, program, new Gone(null), "Early", "Order").Converted.Select(static type => (type.Key, string.Join(", ", type.Value.Order())))));
    }

    [Fact]
    public void ATypeConvertsToAnInterfaceThatTheSameEditAdds()
    {
        var types = Relate([Added("ILater") with { Layout = new(92, 8, []) }, Added("Later") with { Layout = new(93, 8, []) }], static program => program, new Gone(null)).Types;

        Assert.Equal([[92], [92]], types.Select(static type => type.AssignableTypeIds.ToArray()));
    }

    [Fact]
    public void ATypeOfTheProgramThatIsGoneConvertsToNothing()
    {
        var added = Added("ILater");
        var pair = CliTypeIdentity.SzArray(Type("Known"));

        Assert.Empty(Relate([added], program => program with { RuntimeTypes = [Type("Known")] }, new Gone(Type("Known")), "Known").Converted);

        var reader = Made(Parts(new Facts(false), new Gone(pair)));
        Assert.False(reader.Read([added], Having(program => program with { RuntimeTypes = [pair] }), Request(), _program.Services).Holds(out _, out var obstacle));
        Assert.Equal($"{pair} is gone", obstacle);
        // Nothing converts to a class without one below it, so none of the program's types is looked at.
        Assert.True(reader.Read([Added("Marked")], Having(program => program with { RuntimeTypes = [pair] }), Request(), _program.Services).Holds(out var relations, out _));
        Assert.Empty(relations.Converted);
    }

    // What the edit before added is no longer new, and is not among the types of the last full compile.
    [Fact]
    public void AnInstantiationOfTheEditBeforeIsRegistered()
    {
        var shapes = CliTypeIdentity.GenericInstantiation(Identity(_program.Metadata.Types.Single(static type => type.FullName == "System.Collections.Generic.IComparer`1")), [Type("Square")]);

        var type = Assert.Single(Relate([Added("Order")], program => program with { AppendedTypes = [shapes, Type("Plain")] }, new Gone(null), [shapes.CanonicalName]).Types);

        Assert.Equal([100], type.AssignableTypeIds);
    }

    // Of the interfaces it converts to, those of its own element are the ones it is said to have. One of several dimensions has none.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnArrayConvertsByItsElement(bool listed)
    {
        CliTypeIdentity[] program = [Field("Shapes"), Field("Squares"), Field("Integers"), CliTypeIdentity.SzArray(Type("Shape")), CliTypeIdentity.Array(Type("Shape"), 2)];
        var array = _program.Metadata.Types.Single(static type => type.FullName == "System.Array");
        var own = _program.Service<IImplementedInterfaceResolverFactory>().Create(_program.Metadata).GetInterfaces(Identity(array)).Select(static type => type.CanonicalName);
        AddedType Made(CliTypeIdentity type, int number) => new(array, type, 3, new(number, 16, []));

        var types = Relate([Made(CliTypeIdentity.SzArray(Type("Square")), 90), Made(CliTypeIdentity.Array(Type("Square"), 2), 91)], facts => facts with { RuntimeTypes = [.. program] },
            new Gone(null), listed, [.. program.Select(static type => type.CanonicalName).Concat(own).Distinct()]).Types;

        int[] ofProgram = [100, 101, 102, 103, 104];
        Assert.Equal([[100, 101, 103], [104]], types.Select(type => type.AssignableTypeIds.Intersect(ofProgram).Order().ToArray()));
        Assert.Equal(listed ? [101] : [], types[0].ImplementedInterfaceTypeIds);
        Assert.Empty(types[1].ImplementedInterfaceTypeIds);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnArrayOfTheProgramConvertsToAnAddedInterfaceOfItsElement(bool listed)
    {
        CliTypeIdentity[] program = [CliTypeIdentity.SzArray(Type("Square")), CliTypeIdentity.Array(Type("Square"), 2), CliTypeIdentity.SzArray(Type("Plain"))];
        var plain = Identity(_program.Metadata.Types.Single(static type => type.FullName == "System.Collections.IEnumerable"));

        var relations = Relate([Instantiation(Field("Squares"), 90), Instantiation(Field("Shapes"), 91)], facts => facts with { RuntimeTypes = [.. program] },
            new Gone(null), listed, [.. program.Append(plain).Select(static type => type.CanonicalName)]);

        Assert.Equal([(100, "90, 91")], relations.Converted.Select(static type => (type.Key, string.Join(", ", type.Value.Order()))));
        Assert.Equal(listed ? [(100, "90")] : [], relations.Listed.Select(static type => (type.Key, string.Join(", ", type.Value))));
    }

    // The types have the numbers from 100, those the edit adds their own.
    private AddedTypeRelations Relate(AddedType[] added, Func<UnitProgramFacts, UnitProgramFacts> program, Gone gone, params string[] numbered) =>
        Relate(added, program, gone, listed: false, numbered);

    private AddedTypeRelations Relate(AddedType[] added, Func<UnitProgramFacts, UnitProgramFacts> program, Gone gone, bool listed, string[] numbered)
    {
        Assert.True(Made(Parts(new Facts(listed), gone)).Read([.. added], Having(program, numbered), Request(), _program.Services).Holds(out var types, out var obstacle), obstacle);
        return types;
    }

    private KeptCompilation Having(Func<UnitProgramFacts, UnitProgramFacts> program, params string[] numbered)
    {
        var kept = RoundFixtures.Kept(program(EditedMethodFixtures.Program()));
        var names = numbered.Select((name, index) => KeyValuePair.Create(_program.Metadata.Types.Any(type => type.Name == name) ? Type(name).CanonicalName : name, new TypeNumber(100 + index, 100 + index)));
        return kept with { Plans = kept.Plans with { Numbers = ProgramNumbers.None with { Types = ImmutableDictionary<string, TypeNumber>.Empty.AddRange(names) } } };
    }

    private CliTypeIdentity Type(string name) => Added(name).Identity;

    private CliTypeIdentity Identity(TypeDefinitionModel type) => _program.Service<ITypeIdentityResolverFactory>().Create(_program.Metadata).GetTypeIdentity(type.Key);

    private AddedType Instantiation(CliTypeIdentity type, int number) => new(_program.Services.TypeDefinitions.ResolveTypeIdentity(type), type, 0, new(number, 8, []));

    [Fact]
    public void AHeldInstantiationOfATypeThatIsGoneIsAnObstacle()
    {
        Assert.False(Find(listed: false, Registered(), new Gone(Field("Objects")), "Items").Holds(out _, out var obstacle));
        Assert.Equal($"{Field("Objects")} is gone", obstacle);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var parts = Parts(new Facts(false), new Gone(null));
        string[] names = ["assignableTypes", "interfaces", "baseTypes", "layoutBases", "arrays", "finders", "identities", "removed", "facts"];
        for (var part = 0; part < parts.Length; part++)
        {
            var some = parts.Select((value, at) => at == part ? null : value).ToArray();
            Assert.Throws<ArgumentNullException>(names[part], () => Made(some));
        }
        var (reader, kept, request) = (Made(parts), Kept([]), Request());
        Assert.Throws<ArgumentNullException>("kept", () => reader.Read([], null!, request, _program.Services));
        Assert.Throws<ArgumentNullException>("request", () => reader.Read([], kept, null!, _program.Services));
        Assert.Throws<ArgumentNullException>("metadata", () => reader.Read([], kept, request, null!));
    }

    public void Dispose() => _program.Dispose();

    private AddedType[] Read(bool listed, string[] added)
    {
        Assert.True(Find(listed, Registered(), added).Holds(out var types, out var obstacle), obstacle);
        return [.. types.Types];
    }

    private CutoffFinding<AddedTypeRelations> Find(bool listed, ImmutableArray<string> registered, params string[] added) => Find(listed, registered, new Gone(null), added);

    private CutoffFinding<AddedTypeRelations> Find(bool listed, ImmutableArray<string> registered, Gone gone, params string[] added) =>
        Made(Parts(new Facts(listed), gone)).Read([.. added.Select(Added)], Kept(registered), Request(), _program.Services);

    private AddedType Added(string name)
    {
        var type = _program.Metadata.Types.Single(type => type.Key.Assembly.Name == "App" && type.Name == name);
        return new(type, _program.Service<ITypeIdentityResolverFactory>().Create(_program.Metadata).GetTypeIdentity(type.Key), 3, new(90, 16, []));
    }

    private ImmutableArray<string> Registered() => [.. _program.Fields.Select(static field => field.Name)];

    private CliTypeIdentity Field(string name) => _program.Field(name).SignatureType;

    // A registered type's number is its place among the fields.
    private string[] Names(ImmutableArray<int> types) => [.. types.Select(type => Registered()[type - 100]).Order(StringComparer.Ordinal)];

    private EarlyCutoffRequest Request() => RoundFixtures.Request() with { Metadata = _program.Metadata };

    private KeptCompilation Kept(ImmutableArray<string> registered)
    {
        var all = Registered();
        var kept = RoundFixtures.Kept(EditedMethodFixtures.Program() with
        {
            VariantInterfaces = [.. registered.Where(static name => name is not ("Marks" or "OtherMarks" or "Named")).Select(Field)],
        });
        return kept with
        {
            Plans = kept.Plans with
            {
                Numbers = ProgramNumbers.None with
                {
                    Types = registered.ToImmutableDictionary(name => Field(name).CanonicalName, name => new TypeNumber(100 + all.IndexOf(name), 100 + all.IndexOf(name))),
                },
            },
        };
    }

    private object?[] Parts(IRuntimeTypeTableFactReader facts, IRemovedTypeFinderFactory removed) =>
    [
        _program.Service<IAssignableTypeMetadataBuilderFactory>(), _program.Service<IImplementedInterfaceResolverFactory>(), _program.Service<IMetadataIdentityBaseTypeResolverFactory>(),
        _program.Service<ILayoutBaseTypeResolverFactory>(), _program.Service<IArrayInterfaceClassifier>(), _program.Service<ITypeFinderFactory>(), _program.Service<ITypeIdentityResolverFactory>(), removed, facts,
    ];

    private static AddedTypeRelationReader Made(object?[] part) => new((IAssignableTypeMetadataBuilderFactory)part[0]!, (IImplementedInterfaceResolverFactory)part[1]!,
        (IMetadataIdentityBaseTypeResolverFactory)part[2]!, (ILayoutBaseTypeResolverFactory)part[3]!, (IArrayInterfaceClassifier)part[4]!, (ITypeFinderFactory)part[5]!, (ITypeIdentityResolverFactory)part[6]!,
        (IRemovedTypeFinderFactory)part[7]!, (IRuntimeTypeTableFactReader)part[8]!);

    private sealed class Gone(CliTypeIdentity? gone) : IRemovedTypeFinderFactory, IRemovedTypeFinder
    {
        public IRemovedTypeFinder Create(EarlyCutoffRequest request) => this;

        public CliTypeIdentity? Find(CliTypeIdentity type) => type.Equals(gone) ? type : null;
    }

    private sealed class Facts(bool listed) : IRuntimeTypeTableFactReader
    {
        public RuntimeTypeTableFacts Read(IReadOnlySet<InputFingerprint> items) => new(true, false, new(Interfaces: listed));
    }
}
