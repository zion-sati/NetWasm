// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Assemblies;

namespace NetWasm.Compiler.Metadata.Tests.Assemblies;

public sealed class AssemblyDefinitionReaderTests
{
    private const string Source = """
        using System.Diagnostics.CodeAnalysis;
        public static class Features
        {
            public static int Field = 1;
            [FeatureSwitchDefinition("Fixture.Enabled")] public static bool Enabled { get => true; }
            public static bool Plain { get => true; }
            [FeatureSwitchDefinition("Fixture.Written")] public static bool Written { set { } }
            public static System.ReadOnlySpan<byte> Data => new byte[] { 1, 2, 3 };
        }
        public struct Value { public int A; }
        """;

    [Fact]
    public void EveryDefinitionIsReadUnderItsToken()
    {
        using var assembly = CompiledAssembly.Of(Source);

        var definitions = assembly.Definitions();

        Assert.Equal(assembly.Reader.TypeDefinitions.Count, definitions.Types.Count);
        Assert.Equal(assembly.Reader.FieldDefinitions.Count, definitions.Fields.Count);
        Assert.Equal(assembly.Reader.MethodDefinitions.Count, definitions.Methods.Count);
        Assert.Equal(assembly.Reader.PropertyDefinitions.Count, definitions.Properties.Count);
        var features = definitions.Types[assembly.Key(assembly.Type("Features")).MetadataToken];
        Assert.Contains(assembly.Key(assembly.Field("Field")), features.Fields);
        Assert.Contains(assembly.Key(assembly.Method("get_Enabled")), features.Methods);
        Assert.Contains(definitions.Fields.Values, field => field.InitialData.Length == 3);
        Assert.Empty(definitions.CrossAssemblyStructMethods);
        Assert.Empty(definitions.CrossAssemblyCalliSignatures);
    }

    [Fact]
    public void AFeatureSwitchIsItsPropertysGetters()
    {
        using var assembly = CompiledAssembly.Of(Source);
        var methods = assembly.Definitions().Methods;
        string[] names = ["get_Enabled", "get_Plain", "set_Written"];

        Assert.Equal(["Fixture.Enabled", null, null], names
            .Select(name => methods[assembly.Key(assembly.Method(name)).MetadataToken].FeatureSwitch));
        Assert.Throws<ArgumentNullException>("tables", () => AssemblyDefinitionReaderFactory.Create(new ValueTypeDefinitionStackKindResolver(),
            new NativeCallbackDeclarationReader(), NetWasm.Compiler.Core.NativeInterop.NativeLibraryBinding.All, JavaScriptImportBinding.HostInterop).Read(assembly.Image, null!));
    }
}
