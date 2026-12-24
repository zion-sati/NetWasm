// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using NetWasm.Compiler.Metadata.Assemblies.Attributes;
using NetWasm.Compiler.Metadata.Tests.Assemblies;

namespace NetWasm.Compiler.Metadata.Tests.Assemblies.Attributes;

public sealed class AttributeFinderTests
{
    [Fact]
    public void TheFirstAttributeOfTheTypeIsFound()
    {
        using var assembly = CompiledAssembly.Of("""
            using System;
            [AttributeUsage(AttributeTargets.All, AllowMultiple = true)] public sealed class NoteAttribute(string text) : Attribute { }
            [Obsolete, Note("first"), Note("second")] public sealed class Marked { }
            """);
        var attributes = assembly.Reader.GetTypeDefinition(assembly.Type("Marked")).GetCustomAttributes();

        var found = CompiledAssembly.Attributes.Find(assembly.Reader, attributes, "NoteAttribute");

        var value = assembly.Reader.GetBlobReader(found!.Value.Value);
        value.ReadUInt16();
        Assert.Equal("first", value.ReadSerializedString());
        Assert.Null(CompiledAssembly.Attributes.Find(assembly.Reader, attributes, "OtherAttribute"));
        Assert.Throws<ArgumentNullException>("reader", () => CompiledAssembly.Attributes.Find(null!, attributes, "NoteAttribute"));
        Assert.Throws<ArgumentNullException>("typeName", () => CompiledAssembly.Attributes.Find(assembly.Reader, attributes, null!));
    }
}
