// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Assemblies.Types;
using NetWasm.Compiler.Metadata.Tests.Assemblies;

namespace NetWasm.Compiler.Metadata.Tests.Assemblies.Types;

public sealed class EnumMemberReaderTests
{
    private static readonly EntityKey Owner = new(new AssemblyIdentity("A"), 0x02000001);
    private static readonly EnumMemberReader Reader = new();

    [Theory]
    [InlineData("i1", 0xFF)]
    [InlineData("u1", 0xFF)]
    [InlineData("i2", 0xFFFF)]
    [InlineData("u2", 0xFFFF)]
    [InlineData("char", 0xFFFF)]
    [InlineData("i4", 0xFFFFFFFF)]
    [InlineData("u4", 0xFFFFFFFF)]
    [InlineData("i8", ulong.MaxValue)]
    [InlineData("u8", ulong.MaxValue)]
    public void AMembersValueIsCutToItsType(string type, ulong value) =>
        Assert.Equal([new EnumMemberModel("A", value)], Reader.Read([Field(1, "A", ulong.MaxValue)], Type(type)));

    // The value field and an instance field are none; the rest are in declaration order.
    [Fact]
    public void MembersAreTheStaticFieldsInDeclarationOrder()
    {
        Assert.Equal(["A", "B"], Reader.Read(
            [Field(4, "B", 2), Field(1, "value__", null), Field(2, "A", 1), Field(3, "Instance", null, isStatic: false)], Type("i4"))
            .Select(member => member.Name));
        Assert.Throws<ArgumentNullException>("underlyingType", () => Reader.Read([], null!));
    }

    [Fact]
    public void AMemberWithoutAConstantAndAnOddTypeAreRejected()
    {
        Assert.Equal("enum member 'A' has no metadata constant",
            Assert.Throws<BadImageFormatException>(() => Reader.Read([Field(1, "A", null)], Type("i4"))).Message);
        Assert.Equal("enum has unsupported underlying type 'primitive:f4'",
            Assert.Throws<BadImageFormatException>(() => Reader.Read([Field(1, "A", 1)], Type("r4"))).Message);
    }

    private static CliTypeIdentity Type(string name)
    {
        using var assembly = CompiledAssembly.Of("public class Empty { }");
        return assembly.Signatures.GetPrimitiveType(name switch
        {
            "i1" => PrimitiveTypeCode.SByte,
            "u1" => PrimitiveTypeCode.Byte,
            "i2" => PrimitiveTypeCode.Int16,
            "u2" => PrimitiveTypeCode.UInt16,
            "char" => PrimitiveTypeCode.Char,
            "i4" => PrimitiveTypeCode.Int32,
            "u4" => PrimitiveTypeCode.UInt32,
            "i8" => PrimitiveTypeCode.Int64,
            "u8" => PrimitiveTypeCode.UInt64,
            _ => PrimitiveTypeCode.Single,
        });
    }

    private static FieldDefinitionModel Field(int row, string name, ulong? value, bool isStatic = true) =>
        new(new(Owner.Assembly, 0x04000000 | row), Owner, name, CliTypeIdentity.FromStackKind(CliValueKind.I4), isStatic) { LiteralValue = value };
}
