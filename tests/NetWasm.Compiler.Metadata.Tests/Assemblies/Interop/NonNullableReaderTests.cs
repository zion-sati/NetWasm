// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using NetWasm.Compiler.Metadata.Assemblies.Attributes;
using NetWasm.Compiler.Metadata.Assemblies.Interop;
using NetWasm.Compiler.Metadata.Tests.Assemblies;

namespace NetWasm.Compiler.Metadata.Tests.Assemblies.Interop;

public sealed class NonNullableReaderTests
{
    private const string Source = """
        #nullable enable
        using System.Collections.Generic;
        public class Outer
        {
            public string? A; public string? B; public string? C;
            public class Inner { public static string Go(string a, string? b, List<string?> c) => a; }
        }
        public static class Shared { public static string One(string a) => a; public static string Two(string a) => a; }
        #nullable disable
        public static class Oblivious { public static string Old(string a) => a; }
        """;

    [Fact]
    public void AnAnnotationIsThePositionsOwnElseTheNearestContexts()
    {
        using var assembly = CompiledAssembly.Of(Source);
        var reader = new NonNullableReader(CompiledAssembly.Attributes);

        var annotated = reader.Read(assembly.Reader, assembly.Reader.GetMethodDefinition(assembly.Method("Go")), 3);
        var oblivious = reader.Read(assembly.Reader, assembly.Reader.GetMethodDefinition(assembly.Method("Old")), 1);

        Assert.Equal([true, false, true], annotated.Parameters);
        Assert.True(annotated.Result);
        Assert.Equal([true], reader.Read(assembly.Reader, assembly.Reader.GetMethodDefinition(assembly.Method("Go")), 1).Parameters);
        // The compiler annotates the type when its methods agree.
        var shared = reader.Read(assembly.Reader, assembly.Reader.GetMethodDefinition(assembly.Method("One")), 1);
        Assert.Equal((true, true), (Assert.Single(shared.Parameters), shared.Result));
        Assert.Equal([false], oblivious.Parameters);
        Assert.False(oblivious.Result);
        Assert.Throws<ArgumentNullException>("reader", () => reader.Read(null!, default, 0));
    }

    // One byte, or an array whose first element counts; anything else says nothing.
    [Theory]
    [InlineData(new byte[] { 1, 0, 1, 0, 0 }, true)]
    [InlineData(new byte[] { 1, 0, 2, 0, 0 }, false)]
    [InlineData(new byte[] { 0, 0, 1, 0, 0 }, false)]
    [InlineData(new byte[] { 1, 0, 0, 0 }, false)]
    [InlineData(new byte[] { 1, 0, 1, 0, 0, 0, 1, 0, 0 }, true)]
    [InlineData(new byte[] { 1, 0, 0, 0, 0, 0, 0, 0 }, false)]
    public void AnAnnotationsValueIsAByteOrAnArrayOfThem(byte[] value, bool nonNullable)
    {
        using var image = new AttributeImage(blob => blob.WriteBytes(value));

        Assert.Equal(nonNullable, new NonNullableReader(new Finds(image.Attribute))
            .Read(image.Reader, image.Reader.GetMethodDefinition(image.Reader.MethodDefinitions.First()), 0).Result);
    }

    private sealed class Finds(CustomAttribute attribute) : IAttributeFinder
    {
        public CustomAttribute? Find(MetadataReader reader, CustomAttributeHandleCollection attributes, string typeName) => attribute;
    }
}
