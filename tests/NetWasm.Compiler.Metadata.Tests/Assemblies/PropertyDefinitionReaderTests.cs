// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata.Assemblies;

namespace NetWasm.Compiler.Metadata.Tests.Assemblies;

public sealed class PropertyDefinitionReaderTests
{
    [Fact]
    public void APropertysModelNamesItsAccessors()
    {
        using var assembly = CompiledAssembly.Of("""
            public class Properties { public int Both { get; set; } public int this[string key] { get => 1; } public int Written { set { } } }
            """);
        var tables = assembly.Tables();
        var owner = assembly.Key(assembly.Type("Properties"));
        var properties = assembly.Reader.PropertyDefinitions
            .Select(handle => new PropertyDefinitionReader().Read(tables, owner, handle)).ToDictionary(property => property.Name);

        Assert.Equal((assembly.Key(assembly.Method("get_Both")), assembly.Key(assembly.Method("set_Both")), owner, "primitive:i4"),
            (properties["Both"].Getter, properties["Both"].Setter, properties["Both"].DeclaringType, properties["Both"].PropertyType.CanonicalName));
        Assert.Equal(("primitive:string", null), (properties["Item"].IndexParameterTypes.Single().CanonicalName, properties["Item"].Setter));
        Assert.Null(properties["Written"].Getter);
        Assert.Throws<ArgumentNullException>("tables", () => new PropertyDefinitionReader().Read(null!, owner, default));
    }
}
