// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core.StructComparisons;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Core.Tests;

public sealed class StructFieldMethodResolverTests
{
    private static readonly CoreLibrary Library = new();
    private static readonly CliTypeIdentity Struct = CliTypeIdentity.Named(CoreLibrary.Assembly, "System", "Decimal", isValueType: true);
    private static readonly CliTypeIdentity Nullable = CliTypeIdentity.GenericInstantiation(
        CliTypeIdentity.Named(CoreLibrary.Assembly, "System", "Nullable`1", isValueType: true), [Struct]);

    [Theory]
    [InlineData(FieldAnswer.OwnMethod, StructComparison.Equality, "FieldEquals", false)]
    [InlineData(FieldAnswer.NullableOwnMethod, StructComparison.Equality, "NullableFieldEquals", false)]
    [InlineData(FieldAnswer.OwnMethod, StructComparison.HashCode, "FieldHashCode", false)]
    [InlineData(FieldAnswer.NullableOwnMethod, StructComparison.HashCode, "FieldHashCode", true)]
    [InlineData(FieldAnswer.InlineArray, StructComparison.Equality, "InlineArrayEquals", false)]
    [InlineData(FieldAnswer.InlineArray, StructComparison.HashCode, "InlineArrayHashCode", false)]
    public void FindsTheMethodThatAsksTheField(FieldAnswer answer, StructComparison comparison, string expected, bool closedOverNullable)
    {
        var type = answer == FieldAnswer.NullableOwnMethod ? Nullable : Struct;

        var method = Resolver(Library).Resolve(new([], type, answer), comparison);

        var argument = closedOverNullable ? Nullable : Struct;
        Assert.Equal(expected, method.Definition.Name);
        Assert.Equal([argument], method.MethodArguments);
        Assert.Equal([CliTypeIdentity.ManagedByReference(argument)], method.Signature.ParameterSignatureTypes);
        Assert.Equal("System.Runtime.CompilerServices.StructFieldComparison", method.DeclaringType.FullName);
    }

    // Equals(object) needs a box, which a struct of the core library that implements IEquatable<T> does without.
    [Theory]
    [InlineData("Equals(Self)", "EquatableFieldEquals", "NullableEquatableFieldEquals")]
    [InlineData("nonvirtual Equals(Self)", "FieldEquals", "NullableFieldEquals")]
    [InlineData("static Equals(Self)", "FieldEquals", "NullableFieldEquals")]
    [InlineData("Same(Self)", "FieldEquals", "NullableFieldEquals")]
    [InlineData("Equals(I4)", "FieldEquals", "NullableFieldEquals")]
    [InlineData("Equals()", "FieldEquals", "NullableFieldEquals")]
    public void AsksALibraryStructThroughItsEquatable(string declared, string expected, string expectedNullable)
    {
        Assert.Equal(expected, Asked(Struct, declared));
        Assert.Equal(expectedNullable, Asked(Nullable, declared));
    }

    [Fact]
    public void AsksAGenericLibraryStructThroughItsEquatable()
    {
        var generic = CliTypeIdentity.Named(CoreLibrary.Assembly, "System", "Decimal", isValueType: true);
        var closed = CliTypeIdentity.GenericInstantiation(generic, [CliTypeIdentity.FromStackKind(CliValueKind.I4)]);

        Assert.Equal("EquatableFieldEquals", Asked(closed, "Equals(Self<T>)"));
        Assert.Equal("FieldEquals", Asked(closed, "Equals(Self)"));
    }

    // Its two methods may answer differently.
    [Fact]
    public void AsksAStructOfTheProgramThroughObjectsEquals() =>
        Assert.Equal("FieldEquals", Asked(CliTypeIdentity.Named(new("program"), "System", "Decimal", isValueType: true), "Equals(Self)"));

    private static string Asked(CliTypeIdentity type, string declared) => Resolver(new CoreLibrary { Declared = declared })
        .Resolve(new([], type, type == Nullable ? FieldAnswer.NullableOwnMethod : FieldAnswer.OwnMethod), StructComparison.Equality).Definition.Name;

    [Fact]
    public void RejectsWhatNoMethodAnswers()
    {
        var nullables = new NullableTypeResolver();
        Assert.Throws<ArgumentException>(() => Resolver(Library).Resolve(new([], Struct, FieldAnswer.Value), StructComparison.Equality));
        Assert.Throws<ArgumentNullException>(() => Resolver(Library).Resolve(null!, StructComparison.Equality));
        Assert.Throws<ArgumentNullException>(() => new StructFieldMethodResolver(null!, Library, nullables));
        Assert.Throws<ArgumentNullException>(() => new StructFieldMethodResolver(Library, null!, nullables));
        Assert.Throws<ArgumentNullException>(() => new StructFieldMethodResolver(Library, Library, null!));
    }

    private static StructFieldMethodResolver Resolver(CoreLibrary library) => new(library, library, new NullableTypeResolver());

    // The core library: object, the methods that ask a field, and the struct Decimal with one more method of its own. Another
    // assembly's Decimal has the same.
    private sealed class CoreLibrary : ITypeDefinitionResolver, IMethodRepository
    {
        public static readonly AssemblyIdentity Assembly = new("library");
        private const int DeclaredToken = 90;
        private static readonly string[] Names = ["FieldEquals", "NullableFieldEquals", "EquatableFieldEquals", "NullableEquatableFieldEquals",
            "FieldHashCode", "InlineArrayEquals", "InlineArrayHashCode"];

        public string Declared { get; init; } = "Same(Self)";

        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity)
        {
            var named = identity.ElementType ?? identity;
            return named.FullName switch
            {
                null => new(new(Assembly, 10), "System", "Object", IsValueType: false, [], []),
                "System.Decimal" => new(new(named.Assembly!.Value, 30), "System", "Decimal", IsValueType: true, [], [new(named.Assembly!.Value, DeclaredToken)]),
                _ => new(new(Assembly, 20), "System.Runtime.CompilerServices", "StructFieldComparison", IsValueType: false, [],
                    [.. Enumerable.Range(0, Names.Length).Select(index => new EntityKey(Assembly, 100 + index))]),
            };
        }

        public MethodDefinitionModel GetMethod(EntityKey key) => key.MetadataToken != DeclaredToken
            ? new(key, new(Assembly, 20), Names[key.MetadataToken - 100], true,
                new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.I4),
                    [CliTypeIdentity.ManagedByReference(CliTypeIdentity.GenericParameter(method: true, 0))]), 1)
            : new(key, new(key.Assembly, 30), Declared.Contains("Same", StringComparison.Ordinal) ? "Same" : "Equals",
                Declared.StartsWith("static ", StringComparison.Ordinal), new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.I4), Parameters(key.Assembly)), 0)
            {
                IsVirtual = !Declared.StartsWith("nonvirtual ", StringComparison.Ordinal),
            };

        private ImmutableArray<CliTypeIdentity> Parameters(AssemblyIdentity assembly)
        {
            var self = CliTypeIdentity.Named(assembly, "System", "Decimal", isValueType: true);
            return Declared[Declared.IndexOf('(', StringComparison.Ordinal)..] switch
            {
                "()" => [],
                "(I4)" => [CliTypeIdentity.FromStackKind(CliValueKind.I4)],
                "(Self<T>)" => [CliTypeIdentity.GenericInstantiation(self, [CliTypeIdentity.GenericParameter(method: false, 0)])],
                _ => [self],
            };
        }
    }
}
