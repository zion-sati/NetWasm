// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.AddressTakenValues;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.AddressTakenValues;

// The size of a struct whose bytes are all its fields' values, over in-memory type definitions: one that flattens to
// primitives of one width has the count times the width, at any nesting and through a generic instantiation's
// arguments; mixed widths, a reference, a native-sized integer, explicit layout, packing, an inline array, a declared
// size other than the fields' total, a generic parameter or no fields at all give none.
public sealed class PlainStructSizesTests
{
    private static readonly AssemblyIdentity Assembly = new("PlainStructSizesUnitTests");
    private static readonly CliTypeIdentity Single = CliTypeIdentity.Primitive("f4", CliValueKind.F4);
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Int64 = CliTypeIdentity.Primitive("i8", CliValueKind.I8);
    private static readonly CliTypeIdentity UInt64 = CliTypeIdentity.Primitive("u8", CliValueKind.I8);
    private static readonly CliTypeIdentity Byte = CliTypeIdentity.Primitive("u1", CliValueKind.I4);
    private static readonly CliTypeIdentity Double = CliTypeIdentity.Primitive("f8", CliValueKind.F8);
    private static readonly CliTypeIdentity NativeInt = CliTypeIdentity.Primitive("nativeint", CliValueKind.NativeInt);
    private static readonly CliTypeIdentity Object = CliTypeIdentity.Named(Assembly, "System", "Object", isValueType: false);

    // Matrix4x4's sixteen floats and its Impl's four vectors of two ulong halves are both 64 bytes.
    [Fact]
    public void AStructOfOneWidthIsItsFieldsTotal()
    {
        var types = new Types();
        var matrix = types.Struct("Matrix", [.. Enumerable.Repeat(Single, 16)]);
        var half = types.Struct("Half", [UInt64], declaredSize: 8);
        var vector = types.Struct("Vector", [half, half], declaredSize: 16);
        var impl = types.Struct("Impl", [vector, vector, vector, vector]);

        Assert.Equal(64, types.Sizes.Size(matrix));
        Assert.Equal(64, types.Sizes.Size(impl));
        Assert.Equal(16, types.Sizes.Size(vector));
    }

    // Three fields of each primitive: three times its width.
    [Theory]
    [InlineData("bool", 1)]
    [InlineData("i1", 1)]
    [InlineData("u1", 1)]
    [InlineData("char", 2)]
    [InlineData("i2", 2)]
    [InlineData("u2", 2)]
    [InlineData("i4", 4)]
    [InlineData("u4", 4)]
    [InlineData("f4", 4)]
    [InlineData("i8", 8)]
    [InlineData("u8", 8)]
    [InlineData("f8", 8)]
    public void EachPrimitiveCountsItsWidth(string primitive, int width)
    {
        var types = new Types();
        var field = CliTypeIdentity.Primitive(primitive, width == 8 ? primitive == "f8" ? CliValueKind.F8 : CliValueKind.I8
            : primitive == "f4" ? CliValueKind.F4 : CliValueKind.I4);

        Assert.Equal(3 * width, types.Sizes.Size(types.Struct("Fields", [field, field, field])));
    }

    // A struct of a byte and an int pads the byte: no size.
    [Fact]
    public void MixedWidthsHaveNoSize()
    {
        var types = new Types();
        Assert.Null(types.Sizes.Size(types.Struct("Mixed", [Byte, Int32])));
        Assert.Null(types.Sizes.Size(types.Struct("Nested", [types.Struct("Inner", [Int32]), Int64])));
    }

    // A reference, a native-sized integer (its width is the target's) or a pointer has no size here.
    [Fact]
    public void AFieldWithoutAFixedPlainWidthHasNoSize()
    {
        var types = new Types();
        Assert.Null(types.Sizes.Size(types.Struct("Referenced", [Object])));
        Assert.Null(types.Sizes.Size(types.Struct("Native", [NativeInt])));
        Assert.Null(types.Sizes.Size(types.Struct("Pointer", [CliTypeIdentity.ManagedByReference(Int32)])));
    }

    [Fact]
    public void ALayoutThatPlacesFieldsItselfHasNoSize()
    {
        var types = new Types();
        Assert.Null(types.Sizes.Size(types.Struct("Explicit", [Int32, Int32], layout: CliTypeLayoutKind.Explicit)));
        Assert.Null(types.Sizes.Size(types.Struct("Packed", [Int32, Int32], packing: 1)));
        Assert.Null(types.Sizes.Size(types.Struct("Inline", [Int32], inlineArray: 4)));
        Assert.Null(types.Sizes.Size(types.Struct("Padded", [Int32, Int32], declaredSize: 12)));
        Assert.Null(types.Sizes.Size(types.Struct("Outer", [types.Struct("PaddedInner", [Int32], declaredSize: 8)])));
    }

    // A declared size equal to the fields' total, as Vector64 and Vector128 declare theirs, changes nothing.
    [Fact]
    public void ADeclaredSizeOfTheFieldsTotalKeepsIt()
    {
        var types = new Types();
        Assert.Equal(8, types.Sizes.Size(types.Struct("Declared", [Int32, Int32], declaredSize: 8)));
    }

    // A generic struct's fields take its arguments: Pair<float> is two floats; Pair<T> itself is open.
    [Fact]
    public void AGenericInstantiationFlattensItsArguments()
    {
        var types = new Types();
        var pair = types.Struct("Pair`1", [CliTypeIdentity.GenericParameter(method: false, 0), CliTypeIdentity.GenericParameter(method: false, 0)]);
        var closed = CliTypeIdentity.GenericInstantiation(pair, [Single]);

        Assert.Equal(8, types.Sizes.Size(closed));
        Assert.Null(types.Sizes.Size(CliTypeIdentity.GenericInstantiation(pair, [CliTypeIdentity.GenericParameter(method: true, 0)])));
        Assert.Null(types.Sizes.Size(types.Struct("Holder", [CliTypeIdentity.GenericInstantiation(pair, [Object])])));
    }

    // Static and literal fields hold no bytes of the value; a struct with no instance field has no plain size.
    [Fact]
    public void OnlyInstanceFieldsCount()
    {
        var types = new Types();
        var withStatics = types.Struct("WithStatics", [Int32, Double, Int32], statics: [1]);
        var withLiteral = types.Struct("WithLiteral", [Int32, Byte], literals: [1]);

        Assert.Equal(8, types.Sizes.Size(withStatics));
        Assert.Equal(4, types.Sizes.Size(withLiteral));
        Assert.Null(types.Sizes.Size(types.Struct("Empty", [])));
    }

    // A primitive, a class and a by-reference are no struct of fields.
    [Fact]
    public void ATypeThatIsNoStructHasNoSize()
    {
        var types = new Types();
        Assert.Null(types.Sizes.Size(Int32));
        Assert.Null(types.Sizes.Size(Object));
        Assert.Null(types.Sizes.Size(CliTypeIdentity.ManagedByReference(types.Struct("Target", [Int32]))));
    }

    [Fact]
    public void EveryCollaboratorIsRequired()
    {
        var types = new Types();
        Assert.Throws<ArgumentNullException>(() => new PlainStructSizes(null!, types));
        Assert.Throws<ArgumentNullException>(() => new PlainStructSizes(types, null!));
        Assert.Throws<ArgumentNullException>(() => types.Sizes.Size(null!));
    }

    // Type definitions made in memory, each struct's fields numbered from its own token.
    private sealed class Types : ITypeDefinitionResolver, IFieldRepository
    {
        private readonly Dictionary<string, TypeDefinitionModel> _definitions = [];
        private readonly Dictionary<EntityKey, FieldDefinitionModel> _fields = [];
        private int _next = 1;

        public Types() => Sizes = new PlainStructSizes(this, this);

        public PlainStructSizes Sizes { get; }

        public CliTypeIdentity Struct(string name, CliTypeIdentity[] fields, int declaredSize = 0,
            CliTypeLayoutKind layout = CliTypeLayoutKind.Sequential, int packing = 0, int inlineArray = 0,
            int[]? statics = null, int[]? literals = null)
        {
            var type = CliTypeIdentity.Named(Assembly, "Fixture", name, isValueType: true);
            var typeKey = new EntityKey(Assembly, 0x02000000 + _next++);
            var keys = ImmutableArray.CreateBuilder<EntityKey>();
            for (var index = 0; index < fields.Length; index++)
            {
                var key = new EntityKey(Assembly, 0x04000000 + _next++);
                _fields[key] = new FieldDefinitionModel(key, typeKey, $"F{index}", fields[index].StackKind,
                    statics?.Contains(index) == true)
                {
                    SignatureType = fields[index],
                    IsLiteral = literals?.Contains(index) == true,
                };
                keys.Add(key);
            }
            _definitions[type.CanonicalName] = new TypeDefinitionModel(typeKey, "Fixture", name, true, keys.ToImmutable(), [])
            {
                DeclaredSize = declaredSize,
                LayoutKind = layout,
                PackingSize = packing,
                InlineArrayLength = inlineArray,
            };
            return type;
        }

        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) =>
            _definitions[(identity.Shape == CliTypeShape.GenericInstantiation ? identity.ElementType! : identity).CanonicalName];

        public FieldDefinitionModel GetField(EntityKey key) => _fields[key];
    }
}
