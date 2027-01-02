// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.TypeFacts;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis.TypeFacts;

using static TypeFactTestKit;

public sealed class UnextendedClassClassifierTests
{
    private static readonly Definitions Declared = new(
        ("IShape", Interface), ("Base", static definition => definition with { IsAbstract = true }), ("Closed", Sealed));

    private static readonly string[] Program = ["Object", "Lost", "Dog", "Words", "Leaf", "Keyed", "Rows"];

    [Fact]
    public void AClassNoTypeExtendsHasNoOtherClass()
    {
        Assert.True(IsSole(Class("Leaf")));
        Assert.True(IsSole(Generic("Items", Int)));
        Assert.True(IsSole(Text));
    }

    // Dog extends Animal, and Words the string instantiation of List only.
    [Fact]
    public void AClassATypeExtendsMayHoldThatOne()
    {
        Assert.False(IsSole(Class("Animal")));
        Assert.False(IsSole(Generic("List", Text)));
        Assert.True(IsSole(Generic("List", Int)));
        // Named without what it is made of, it may be any.
        Assert.False(IsSole(Class("List")));
        Assert.True(IsSole(Class("Dog")));
    }

    // Keyed<T> extends Map<string, T>, and Rows<T> Table<T[]>.
    [Fact]
    public void ATypeParameterMayBeAnyType()
    {
        Assert.False(IsSole(Generic("Map", Text, Int)));
        Assert.False(IsSole(Generic("Map", Text, Class("Dog"))));
        Assert.True(IsSole(Generic("Map", Int, Int)));
        Assert.False(IsSole(Generic("Table", CliTypeIdentity.SzArray(Int))));
    }

    // A sealed class the other classifier does not count, as a variant delegate, is not this one's to count.
    [Fact]
    public void NoOtherTypeCounts()
    {
        Assert.False(IsSole(Class("IShape")));
        Assert.False(IsSole(Class("Base")));
        Assert.False(IsSole(Class("Closed")));
        Assert.False(IsSole(Struct("Point")));
        Assert.False(IsSole(CliTypeIdentity.SzArray(Class("Leaf"))));
        Assert.False(IsSole(Anything));
    }

    [Fact]
    public void ItsServicesAreRequired()
    {
        var (sole, names) = (new Strings(), new Names());

        Assert.Throws<ArgumentNullException>(() => new UnextendedClassClassifier(null!, [], Declared, names, names));
        Assert.Throws<ArgumentNullException>(() => new UnextendedClassClassifier(sole, [], null!, names, names));
        Assert.Throws<ArgumentNullException>(() => new UnextendedClassClassifier(sole, [], Declared, null!, names));
        Assert.Throws<ArgumentNullException>(() => new UnextendedClassClassifier(sole, [], Declared, names, null!));
    }

    // Lost's base is in an assembly the program does not have.
    private static bool IsSole(CliTypeIdentity type)
    {
        var names = new Names();
        return new UnextendedClassClassifier(new Strings(),
            [.. Program.Select(static name => Declared.ResolveTypeIdentity(Class(name)))],
            Declared, names, names).IsSole(type);
    }

    private sealed class Strings : ISoleRuntimeTypeClassifier
    {
        public bool IsSole(CliTypeIdentity type) => type == Text;
    }

    private sealed class Names : ITypeIdentityResolver, IBaseTypeIdentityResolver
    {
        public CliTypeIdentity GetTypeIdentity(EntityKey type) =>
            Program.Select(Class).Single(named => Declared.ResolveTypeIdentity(named).Key == type);

        public CliTypeIdentity? GetBaseTypeIdentity(CliTypeIdentity type) => type.FullName switch
        {
            "Fixture.Object" => null,
            "Fixture.Lost" => throw new CompilerException(new CompilerDiagnostic(DiagnosticCode.CompilerInvariant, "missing")),
            "Fixture.Dog" => Class("Animal"),
            "Fixture.Words" => Generic("List", Text),
            "Fixture.Keyed" => Generic("Map", Text, CliTypeIdentity.GenericParameter(method: false, 0)),
            "Fixture.Rows" => Generic("Table", CliTypeIdentity.SzArray(CliTypeIdentity.GenericParameter(method: false, 0))),
            _ => Class("Object"),
        };
    }
}
