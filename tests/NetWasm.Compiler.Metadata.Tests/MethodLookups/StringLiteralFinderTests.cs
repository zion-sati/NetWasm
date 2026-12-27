// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using NetWasm.Compiler.Metadata.MethodLookups;
using NetWasm.Compiler.Metadata.Tests.Assemblies;

namespace NetWasm.Compiler.Metadata.Tests.MethodLookups;

public sealed class StringLiteralFinderTests
{
    [Theory]
    [InlineData("first", true)]
    [InlineData("last", true)]
    // In a longer one, the name of a method, and in no assembly.
    [InlineData("irst", false)]
    [InlineData("M", false)]
    [InlineData("other", false)]
    public void FindsAWholeLiteral(string text, bool expected)
    {
        using var assembly = CompiledAssembly.Of("""public class C { public static string M(bool one) => one ? "first" : "" + 1 + "last"; }""");

        Assert.Equal(expected, new StringLiteralFinder().Finds(assembly.Reader, new HashSet<string> { "absent", text }));
    }

    [Fact]
    public void AnAssemblyWithoutLiteralsHasNone()
    {
        using var assembly = CompiledAssembly.Of("public class C { }");

        Assert.False(new StringLiteralFinder().Finds(assembly.Reader, new HashSet<string> { "C" }));
    }

    // The C# compiler always writes the heap of literals; other tools leave out an empty one.
    [Fact]
    public void AnAssemblyWithoutTheirHeapHasNone()
    {
        using var assembly = CompiledAssembly.Of("public class C { }");
        var bytes = assembly.Bytes.ToArray();
        bytes.AsSpan(bytes.AsSpan().IndexOf("#US\0"u8), 3).Fill((byte)'-');
        using var image = new PEReader(ImmutableArray.Create(bytes));
        var reader = image.GetMetadataReader();
        Assert.Equal(0, reader.GetHeapSize(HeapIndex.UserString));

        Assert.False(new StringLiteralFinder().Finds(reader, new HashSet<string> { "C" }));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        using var assembly = CompiledAssembly.Of("public class C { }");

        Assert.Throws<ArgumentNullException>("assembly", () => new StringLiteralFinder().Finds(null!, new HashSet<string>()));
        Assert.Throws<ArgumentNullException>("texts", () => new StringLiteralFinder().Finds(assembly.Reader, null!));
    }
}
