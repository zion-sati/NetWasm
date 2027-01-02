// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core.Tests;

public sealed class PrimitiveStorageWidthsTests
{
    private static readonly AssemblyIdentity Assembly = new("Storage");

    // Types of one width and one extension share storage.
    [Theory]
    [InlineData("i4", CliValueKind.I4, "i4")]
    [InlineData("u4", CliValueKind.I4, "i4")]
    [InlineData("i8", CliValueKind.I8, "i8")]
    [InlineData("u8", CliValueKind.I8, "i8")]
    [InlineData("f4", CliValueKind.F4, "f4")]
    [InlineData("f8", CliValueKind.F8, "f8")]
    [InlineData("nativeint", CliValueKind.NativeInt, "native")]
    [InlineData("nativeuint", CliValueKind.NativeInt, "native")]
    [InlineData("u1", CliValueKind.I4, "u1")]
    [InlineData("bool", CliValueKind.I4, "u1")]
    [InlineData("i1", CliValueKind.I4, "i1")]
    [InlineData("u2", CliValueKind.I4, "u2")]
    [InlineData("char", CliValueKind.I4, "u2")]
    [InlineData("i2", CliValueKind.I4, "i2")]
    public void EachPrimitiveHasItsWidth(string name, CliValueKind kind, string width) =>
        Assert.Equal(width, PrimitiveStorageWidths.Of(CliTypeIdentity.Primitive(name, kind)));

    // An enum is stored as its underlying type.
    [Fact]
    public void AnEnumIsStoredAsItsUnderlyingType()
    {
        var state = CliTypeIdentity.Named(Assembly, "Example", "State", true)
            .WithStackStorageType(CliTypeIdentity.Primitive("u2", CliValueKind.I4));

        Assert.Equal("u2", PrimitiveStorageWidths.Of(state));
    }

    // A struct, a class, an enum whose identity carries no underlying type, and a primitive with no storage width have
    // none.
    [Fact]
    public void OtherTypesHaveNone()
    {
        Assert.Null(PrimitiveStorageWidths.Of(CliTypeIdentity.Named(Assembly, "Example", "Point", true)));
        Assert.Null(PrimitiveStorageWidths.Of(CliTypeIdentity.Named(Assembly, "Example", "Shape", false)));
        Assert.Null(PrimitiveStorageWidths.Of(CliTypeIdentity.Primitive("object", CliValueKind.ManagedReference, isValueType: false)));
    }

    // CIL stores a byte and a bool as stind.i1, a char as stind.i2.
    [Theory]
    [InlineData("bool", CliValueKind.I4, "i1", CliValueKind.I4, true)]
    [InlineData("char", CliValueKind.I4, "i2", CliValueKind.I4, true)]
    [InlineData("u4", CliValueKind.I4, "i4", CliValueKind.I4, true)]
    [InlineData("i2", CliValueKind.I4, "i1", CliValueKind.I4, false)]
    [InlineData("f4", CliValueKind.F4, "i4", CliValueKind.I4, false)]
    public void AStoresBytesHaveNoSign(string one, CliValueKind oneKind, string other, CliValueKind otherKind, bool alike) =>
        Assert.Equal(alike, PrimitiveStorageWidths.StoredBytesOf(CliTypeIdentity.Primitive(one, oneKind)) ==
            PrimitiveStorageWidths.StoredBytesOf(CliTypeIdentity.Primitive(other, otherKind)));

    [Fact]
    public void AStructStoresNoOnePrimitivesBytes() =>
        Assert.Null(PrimitiveStorageWidths.StoredBytesOf(CliTypeIdentity.Named(Assembly, "Example", "Point", true)));

    [Fact]
    public void ANullTypeThrows()
    {
        Assert.Throws<ArgumentNullException>(() => PrimitiveStorageWidths.Of(null!));
        Assert.Throws<ArgumentNullException>(() => PrimitiveStorageWidths.StoredBytesOf(null!));
    }
}
