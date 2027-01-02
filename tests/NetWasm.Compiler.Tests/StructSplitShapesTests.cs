// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.AddressTakenValues;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// The rule for which structs split into a local a field, apart from the replacer that applies it (its own tests cover the
// layouts and fields that keep a struct whole).
public sealed class StructSplitShapesTests
{
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Single = CliTypeIdentity.Primitive("f4", CliValueKind.F4);

    // struct Pair<T> { T First; int Second; }
    private static readonly CliTypeIdentity Pair = CliTypeIdentity.Named(Assembly, "Fixture", "Pair`1", isValueType: true);

    // A generic struct's fields are those of its instantiation, with the type arguments in place of the parameters.
    [Fact]
    public void AGenericStructSplitsIntoItsInstantiationsFields()
    {
        var instantiation = CliTypeIdentity.GenericInstantiation(Pair, [Single]);

        var shape = Shapes(Definition("Fixture", "Pair`1", CliTypeIdentity.GenericParameter(method: false, 0)))
            .Shape(instantiation);

        Assert.NotNull(shape);
        Assert.Equal([Single, Int32], shape.Fields.Select(static field => field.Type));
        Assert.All(shape.Fields, field => Assert.Equal(instantiation, field.Instance.DeclaringType));
        Assert.False(shape.DeclaredSize);
        Assert.Equal(2, shape.Leaves);
    }

    // An enum that a type reference names is a value type there, and an integer by its definition: the struct splits for both.
    [Theory]
    [InlineData("i4", CliValueKind.I4)]
    [InlineData("i8", CliValueKind.I8)]
    public void AnEnumFieldIsAScalarHoweverItIsNamed(string storage, CliValueKind kind)
    {
        var integer = CliTypeIdentity.Primitive(storage, kind);
        var choice = CliTypeIdentity.Named(Assembly, "Fixture", "Choice", isValueType: true);
        var shapes = Shapes(Definition("Fixture", "Pair`1", CliTypeIdentity.GenericParameter(method: false, 0)),
            (new(new(Assembly, 0x02000200), "Fixture", "Choice", true, [], []) { IsEnum = true, EnumUnderlyingType = integer }, []));

        foreach (var named in new[] { choice, choice.WithStackStorageType(integer) })
        {
            var shape = shapes.Shape(CliTypeIdentity.GenericInstantiation(Pair, [named]));

            Assert.NotNull(shape);
            Assert.Equal(2, shape.Leaves);
            Assert.Equal((choice, kind, integer), (shape.Fields[0].Type, shape.Fields[0].Type.StackKind, shape.Fields[0].Type.StackStorageType));
        }
    }

    // The argument-list types keep their storage, though two ints of any other name split.
    [Theory]
    [InlineData("TypedReference", false)]
    [InlineData("ArgIterator", false)]
    [InlineData("RuntimeArgumentHandle", false)]
    [InlineData("Range", true)]
    public void ArgumentListTypesStayWhole(string name, bool splits)
    {
        var type = CliTypeIdentity.Named(Assembly, "System", name, isValueType: true);

        Assert.Equal(splits, Shapes(Definition("System", name, Int32)).Shape(type) is not null);
    }

    // A v128 value, which Vector4, Quaternion and Plane lower to, stays one value.
    [Fact]
    public void AVectorValueStaysWhole() =>
        Assert.Null(Shapes().Shape(CliTypeIdentity.FromStackKind(CliValueKind.V128)));

    [Fact]
    public void ItNeedsItsCollaboratorsAndAType()
    {
        var program = new Program([]);
        Assert.Throws<ArgumentNullException>(() => new StructSplitShapes(null!, program));
        Assert.Throws<ArgumentNullException>(() => new StructSplitShapes(program, null!));
        Assert.Throws<ArgumentNullException>(() => Shapes().Shape(null!));
    }

    private static StructSplitShapes Shapes(params (TypeDefinitionModel Type, FieldDefinitionModel[] Fields)[] types)
    {
        var program = new Program(types);
        return new(program, program);
    }

    // A struct of the two fields First, of the given type, and Second, an int.
    private static (TypeDefinitionModel, FieldDefinitionModel[]) Definition(string @namespace, string name, CliTypeIdentity first)
    {
        var key = new EntityKey(Assembly, 0x02000100);
        FieldDefinitionModel[] fields =
        [
            new(new(Assembly, 0x04000100), key, "First", first.StackKind, IsStatic: false) { SignatureType = first },
            new(new(Assembly, 0x04000101), key, "Second", CliValueKind.I4, IsStatic: false) { SignatureType = Int32 },
        ];
        return (new(key, @namespace, name, true, [.. fields.Select(static field => field.Key)], []), fields);
    }

    private sealed class Program((TypeDefinitionModel Type, FieldDefinitionModel[] Fields)[] types) :
        ITypeDefinitionResolver, IFieldRepository
    {
        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity)
        {
            var named = identity.Shape == CliTypeShape.GenericInstantiation ? identity.ElementType! : identity;
            return types.Single(type => $"{type.Type.Namespace}.{type.Type.Name}" == named.FullName).Type;
        }

        public FieldDefinitionModel GetField(EntityKey key) => types.SelectMany(static type => type.Fields).Single(field => field.Key == key);
    }
}
