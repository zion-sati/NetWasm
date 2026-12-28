// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata.MethodLookups;
using NetWasm.Compiler.Metadata.Tests.Assemblies;

namespace NetWasm.Compiler.Metadata.Tests.MethodLookups;

public sealed class MemberLookupReferenceReaderTests
{
    [Theory]
    [InlineData("""typeof(C).GetMethod("M")""", true)]
    [InlineData("""typeof(C).GetField("M")""", true, MemberLookup.Field)]
    [InlineData("""typeof(C).GetMethod("M")""", false, MemberLookup.Field)]
    [InlineData("""typeof(C).GetMethod("M", 0, [])""", true)]
    [InlineData("""typeof(C).GetField("M")""", false)]
    [InlineData("""((System.Func<object>)(() => null!)).Method""", false)]
    [InlineData("""new Other().GetMethod("M")""", false)]
    [InlineData("""typeof(System.Reflection.PropertyInfo).GetProperties()""", false)]
    [InlineData("""new System.Collections.Generic.List<int>().Count""", false)]
    public void OnlyACallOfTypesOwnLookupIsOne(string expression, bool expected, string operation = MemberLookup.Method)
    {
        using var assembly = CompiledAssembly.Of($$"""
            public class Other { public object GetMethod(string name) => name; }
            public class C { public static object M() => {{expression}}; }
            """);

        Assert.Equal(expected, !new MemberLookupReferenceReader().Read(assembly.Reader, operation).IsEmpty);
    }

    // Another library's type of the name, or of the namespace, is not Type.
    [Fact]
    public void AnotherTypesGetMethodIsNotOne()
    {
        using var assembly = CompiledAssembly.Of("""
            public class C { public static object? M(System.Reflection.PropertyInfo property) => property.GetMethod; }
            """);

        Assert.Empty(new MemberLookupReferenceReader().Read(assembly.Reader, MemberLookup.Method));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        using var assembly = CompiledAssembly.Of("public class C { }");

        Assert.Throws<ArgumentNullException>("assembly", () => new MemberLookupReferenceReader().Read(null!, MemberLookup.Method));
        Assert.Throws<ArgumentNullException>("operation", () => new MemberLookupReferenceReader().Read(assembly.Reader, null!));
    }
}
