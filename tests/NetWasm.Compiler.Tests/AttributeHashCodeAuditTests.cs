// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// Every attribute in NetWasm's framework that compares by value hashes by value, so equal attributes hash alike as on
// desktop .NET (AttributeHashCodeAudit says why NetWasm needs each to say so).
public sealed class AttributeHashCodeAuditTests
{
    [Fact]
    public void FrameworkAttributesThatCompareByValueHashByValue()
    {
        var root = TestAssets.FindRepositoryRoot();
        var coreLib = Path.Combine(root, "src", "NetWasm.CoreLib", "bin", "Release", "net10.0", "NetWasm.CoreLib.dll");
        var framework = TestAssets.FrameworkAssemblies(root);
        Assert.True(File.Exists(coreLib) && framework.Count > 0,
            "Build src/NetWasm.CoreLib and src/NetWasm.App.Runtime in Release first.");

        var found = AttributeHashCodeAudit.Find(
            [coreLib, .. framework.Where(path => Path.GetFileName(path) != "NetWasm.CoreLib.dll")]);

        Assert.True(found.Count == 0,
            "These attributes compare by value but hash by identity on NetWasm, so equal instances hash apart. Give " +
            "each a GetHashCode over the value its Equals compares:\n" + string.Join('\n', found));
    }

    [Fact]
    public void FindsEachShapeThatHashesEqualAttributesApart()
    {
        using var directory = new TemporaryDirectory();
        var path = Compile(directory.Path, "Shapes", """
            using System;

            namespace W
            {
                // Equals by value, the hash returned to Attribute's: found.
                public sealed class BaseHash : Attribute
                {
                    public int V;
                    public override bool Equals(object? o) => o is BaseHash b && b.V == V;
                    public override int GetHashCode() => base.GetHashCode();
                }

                // Equals by value and no GetHashCode at all: found.
                public sealed class NoHash : Attribute
                {
                    public int V;
                    public override bool Equals(object? o) => o is NoHash b && b.V == V;
                }

                // Equals and GetHashCode by value: kept.
                public class ValueHash : Attribute
                {
                    public int V;
                    public override bool Equals(object? o) => o is ValueHash b && b.V == V;
                    public override int GetHashCode() => V;
                }

                // A narrower Equals over a base that hashes by value: kept, equal instances share the base's value.
                public sealed class Narrower : ValueHash
                {
                    public int W;
                    public override bool Equals(object? o) => o is Narrower n && n.V == V && n.W == W;
                }

                // A nested attribute with the base's hash: found, under its nested name.
                public static class Outer
                {
                    public sealed class Nested : Attribute
                    {
                        public string? S;
                        public override bool Equals(object? o) => o is Nested n && n.S == S;
                        public override int GetHashCode() { return base.GetHashCode(); }
                    }
                }

                // Identity equality and identity hash agree: kept.
                public sealed class Identity : Attribute
                {
                    public int V;
                }

                // Not an attribute: kept.
                public sealed class Plain
                {
                    public override bool Equals(object? o) => o is Plain;
                    public override int GetHashCode() => base.GetHashCode();
                }
            }
            """);

        Assert.Equal(["Shapes: W.BaseHash", "Shapes: W.NoHash", "Shapes: W.Outer+Nested"],
            AttributeHashCodeAudit.Find([path]));
    }

    private static string Compile(string directory, string name, string source)
    {
        var compilation = CSharpCompilation.Create(name, [CSharpSyntaxTree.ParseText(source)], Runtime(),
            new(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        var path = Path.Combine(directory, name + ".dll");
        var result = compilation.Emit(path);
        Assert.True(result.Success, string.Join('\n', result.Diagnostics));
        return path;
    }

    private static IEnumerable<MetadataReference> Runtime() =>
        ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Where(path => Path.GetFileName(path) is "System.Runtime.dll" or "System.Private.CoreLib.dll")
            .Select(path => MetadataReference.CreateFromFile(path));

    private sealed class TemporaryDirectory : IDisposable
    {
        public string Path { get; } = System.IO.Directory.CreateDirectory(
            System.IO.Path.Combine(System.IO.Path.GetTempPath(), "netwasm-attribute-hash-" + Guid.NewGuid().ToString("N"))).FullName;

        public void Dispose() => System.IO.Directory.Delete(Path, recursive: true);
    }
}
