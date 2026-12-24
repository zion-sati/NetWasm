// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Assemblies.Interop;
using NetWasm.Compiler.Metadata.Tests.Assemblies;

namespace NetWasm.Compiler.Metadata.Tests.Assemblies.Interop;

public sealed class InteropAttributeReaderTests
{
    private const string Header = InteropSource.Usings + InteropSource.Attributes;

    [Fact]
    public void EachAttributeDeclaresItsBoundary()
    {
        using var assembly = CompiledAssembly.Of(Header + """
            public static class Calls
            {
                [JSImport("in", "main.js"), DebuggerNonUserCode] public static void Import([JSMarshalAs<JSType.BigInt>] long a) { }
                [JSImportPromise("later")] public static void Promise(int a) { }
                [JSExport("out"), System.Obsolete] public static string? Export(string a, string? b) => b;
                [WitImport("scope", "in")] public static void WitImport() { }
                [ComponentBuiltIn("$root", "task")] public static void BuiltIn() { }
                [WitExport("scope", "out")] public static void WitExport() { }
                [ComponentExport("run")] public static void Lift() { }
                [WitPostReturn("scope", "after")] public static void PostReturn() { }
                public static void Plain() { }
            }
            """);

        Assert.Equal(new InteropDeclarations { Import = new("in", "main.js") { MarshalAs = new(["BigInt"], null) }, IsGenerated = true },
            Read(assembly, "Import"));
        Assert.Equal(new InteropDeclarations { Import = new("later", null) { IsPromise = true } }, Read(assembly, "Promise"));
        var export = Read(assembly, "Export").Export!;
        Assert.Equal("out", export.ExportName);
        Assert.Equal(["a", "b"], export.ParameterNames);
        Assert.Equal([true, false], export.NonNullableParameters);
        Assert.False(export.NonNullableResult);
        Assert.Equal(new InteropDeclarations { WitImport = new("scope", "in") }, Read(assembly, "WitImport"));
        Assert.Equal(new InteropDeclarations { WitImport = new("$root", "task") { IsCanonicalBuiltIn = true } }, Read(assembly, "BuiltIn"));
        Assert.Equal(new InteropDeclarations { WitExport = new("scope", "out") }, Read(assembly, "WitExport"));
        Assert.Equal(new InteropDeclarations { WitExport = new("", "run") { IsComponentLift = true } }, Read(assembly, "Lift"));
        Assert.Equal(new InteropDeclarations { WitPostReturn = new("scope", "after") }, Read(assembly, "PostReturn"));
        Assert.Equal(new InteropDeclarations(), Read(assembly, "Plain"));
        Assert.Throws<ArgumentNullException>("reader", () => Reader().Read(null!, default, AttributeImage.Key, 0));
    }

    [Theory]
    [InlineData("JSImport(\"a\"), JSImport(\"b\")", "JSImport")]
    [InlineData("JSImport(\"a\"), JSImportPromise(\"b\")", "JSImport")]
    [InlineData("JSExport, JSExport", "JSExport")]
    [InlineData("WitImport(\"a\", \"b\"), WitImport(\"a\", \"b\")", "WitImport")]
    [InlineData("WitImport(\"a\", \"b\"), ComponentBuiltIn(\"a\", \"b\")", "WitImport or ComponentBuiltIn")]
    [InlineData("WitExport(\"a\", \"b\"), ComponentExport(\"b\")", "WitExport or ComponentExport")]
    [InlineData("WitExport(\"a\", \"b\"), WitExport(\"a\", \"b\")", "WitExport")]
    [InlineData("WitPostReturn(\"a\", \"b\"), WitPostReturn(\"a\", \"b\")", "WitPostReturn")]
    public void ABoundaryIsDeclaredOnce(string attributes, string names)
    {
        using var assembly = CompiledAssembly.Of($"{Header} public static class Calls {{ [{attributes}] public static void Go() {{ }} }}");

        AttributeImage.Rejects($"multiple {names} attributes are not supported", () => Read(assembly, "Go"));
    }

    private static InteropDeclarations Read(CompiledAssembly assembly, string name)
    {
        var handle = assembly.Method(name);
        return Reader().Read(assembly.Reader, assembly.Reader.GetMethodDefinition(handle), AttributeImage.Key,
            assembly.Signature(handle).ParameterTypes.Length);
    }

    private static InteropAttributeReader Reader() => new(CompiledAssembly.Names, new JSImportReader(), new JSExportReader(),
        new WitNameReader(), new JSMarshalAsReader(), new ParameterNameReader(), new NonNullableReader(CompiledAssembly.Attributes));
}
