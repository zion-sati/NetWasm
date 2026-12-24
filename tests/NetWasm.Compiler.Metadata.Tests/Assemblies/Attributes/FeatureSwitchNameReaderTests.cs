// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using NetWasm.Compiler.Metadata.Assemblies.Attributes;
using NetWasm.Compiler.Metadata.Tests.Assemblies;

namespace NetWasm.Compiler.Metadata.Tests.Assemblies.Attributes;

public sealed class FeatureSwitchNameReaderTests
{
    [Fact]
    public void APropertyNamesItsSwitch()
    {
        using var assembly = CompiledAssembly.Of("""
            using System.Diagnostics.CodeAnalysis;
            public static class Features
            {
                [FeatureSwitchDefinition("Fixture.Enabled")] public static bool Enabled => true;
                public static bool Plain => true;
            }
            """);
        var reader = new FeatureSwitchNameReader(CompiledAssembly.Attributes);

        Assert.Equal(["Fixture.Enabled", null], assembly.Reader.PropertyDefinitions
            .Select(handle => reader.Read(assembly.Reader, assembly.Reader.GetPropertyDefinition(handle))));
        Assert.Throws<ArgumentNullException>("reader", () => reader.Read(null!, default));
    }

    [Fact]
    public void AnAttributeWithoutItsPrologNamesNone()
    {
        using var image = AttributeImage.Strings(["Fixture.Enabled"], prolog: 0);
        using var assembly = CompiledAssembly.Of("public static class Features { public static bool Plain => true; }");
        var property = assembly.Reader.GetPropertyDefinition(assembly.Reader.PropertyDefinitions.Single());

        Assert.Null(new FeatureSwitchNameReader(new Finds(image.Attribute)).Read(image.Reader, property));
    }

    private sealed class Finds(CustomAttribute attribute) : IAttributeFinder
    {
        public CustomAttribute? Find(MetadataReader reader, CustomAttributeHandleCollection attributes, string typeName) => attribute;
    }
}
