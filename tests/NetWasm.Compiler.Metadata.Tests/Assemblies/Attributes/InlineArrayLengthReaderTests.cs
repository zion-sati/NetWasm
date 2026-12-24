// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Assemblies.Attributes;
using NetWasm.Compiler.Metadata.Tests.Assemblies;

namespace NetWasm.Compiler.Metadata.Tests.Assemblies.Attributes;

public sealed class InlineArrayLengthReaderTests
{
    private static readonly EntityKey Key = new(new AssemblyIdentity("A"), 0x02000001);

    [Fact]
    public void AnInlineArrayHasItsLengthAndAnyOtherTypeNone()
    {
        using var assembly = CompiledAssembly.Of("""
            [System.Runtime.CompilerServices.InlineArray(7)] public struct Buffer { private int _first; }
            [System.Obsolete] public struct Plain { }
            """);
        var reader = new InlineArrayLengthReader(CompiledAssembly.Names);
        string[] names = ["Buffer", "Plain"];

        Assert.Equal([7, 0], names
            .Select(name => reader.Read(assembly.Reader, assembly.Reader.GetTypeDefinition(assembly.Type(name)), Key)));
        Assert.Throws<ArgumentNullException>("reader", () => reader.Read(null!, default, Key));
    }

    [Theory]
    [InlineData(0, 3, 0, "has an invalid InlineArray attribute prolog")]
    [InlineData(1, 0, 0, "has an invalid InlineArray length or named arguments")]
    [InlineData(1, 3, 1, "has an invalid InlineArray length or named arguments")]
    [InlineData(1, 3, 0, "has an invalid InlineArray length or named arguments", true)]
    [InlineData(1, 3, 0, "has multiple InlineArray attributes", false, true)]
    public void AMalformedAttributeIsRejected(int prolog, int length, int named, string message, bool trailing = false, bool twice = false)
    {
        using var image = new AttributeImage(value =>
        {
            value.WriteUInt16((ushort)prolog);
            value.WriteInt32(length);
            value.WriteUInt16((ushort)named);
            if (trailing) value.WriteByte(1);
        }, twice: twice);

        var failure = Assert.Throws<BadImageFormatException>(() => new InlineArrayLengthReader(new IsInlineArray())
            .Read(image.Reader, image.Reader.GetTypeDefinition(image.Reader.TypeDefinitions.First()), Key));

        Assert.Equal($"type '{Key}' {message}", failure.Message);
    }

    private sealed class IsInlineArray : IAttributeTypeNameReader
    {
        public string Read(MetadataReader reader, EntityHandle constructor) => "System.Runtime.CompilerServices.InlineArrayAttribute";
    }
}
