// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata.Tests.Assemblies;

namespace NetWasm.Compiler.Metadata.Tests;

public sealed class MethodLookupReferenceFinderTests
{
    [Theory]
    [InlineData("""typeof(C).GetMethod("M")""", true)]
    [InlineData("""typeof(C).GetMethod("M", 0, [])""", true)]
    [InlineData("""typeof(C).GetField("M")""", false)]
    [InlineData("""((System.Func<object>)(() => null!)).Method""", false)]
    [InlineData("""new Other().GetMethod("M")""", false)]
    [InlineData("""typeof(System.Reflection.PropertyInfo).GetProperties()""", false)]
    [InlineData("""new System.Collections.Generic.List<int>().Count""", false)]
    public void OnlyACallOfTypesGetMethodIsOne(string expression, bool expected)
    {
        using var assembly = CompiledAssembly.Of($$"""
            public class Other { public object GetMethod(string name) => name; }
            public class C { public static object M() => {{expression}}; }
            """);

        Assert.Equal(expected, MethodLookupReferenceFinderFactory.Create().Finds(assembly.Reader));
    }

    // Another library's type of the name, or of the namespace, is not Type.
    [Fact]
    public void AnotherTypesGetMethodIsNotOne()
    {
        using var assembly = CompiledAssembly.Of("""
            public class C { public static object? M(System.Reflection.PropertyInfo property) => property.GetMethod; }
            """);

        Assert.False(new MethodLookupReferenceFinder().Finds(assembly.Reader));
    }

    [Fact]
    public void NeedsAnAssembly() => Assert.Throws<ArgumentNullException>("assembly", () => new MethodLookupReferenceFinder().Finds(null!));
}
