// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using NetWasm.Compiler.Metadata.Assemblies.Attributes;
using NetWasm.Compiler.Metadata.Assemblies.Interop;
using NetWasm.Compiler.Metadata.Tests.TypeNames;

namespace NetWasm.Compiler.Metadata.Tests.Assemblies.Interop;

public sealed class GeneratedExportWrapperFinderTests
{
    [Theory]
    [InlineData("__Wrapper_Go_123", true, true)]
    [InlineData("__Wrapper_Go_-123", true, true)]
    [InlineData("__Wrapper_Go_123", false, false)]
    [InlineData("__Wrapper_Go_12a", true, false)]
    [InlineData("__Wrapper_Go_-", true, false)]
    [InlineData("__Wrapper_Go_", true, false)]
    [InlineData("__Wrapper_Stop_123", true, false)]
    public void AWrapperIsNamedForItsMethodWithAHashAndMarked(string name, bool marked, bool found)
    {
        using var metadata = TypeNameFixture.Read(builder =>
        {
            builder.AddTypeDefinition(default, default, builder.GetOrAddString("Exports"), default, MetadataTokens.FieldDefinitionHandle(1),
                MetadataTokens.MethodDefinitionHandle(1));
            foreach (var method in new[] { "Go", name })
                builder.AddMethodDefinition(MethodAttributes.Static, default, builder.GetOrAddString(method), default, -1, MetadataTokens.ParameterHandle(1));
        });
        var reader = metadata.GetMetadataReader();
        var go = reader.GetMethodDefinition(reader.MethodDefinitions.First());
        var finder = new GeneratedExportWrapperFinder(new Marks(marked));

        Assert.Equal(found, finder.Find(reader, go, "Go"));
        Assert.Throws<ArgumentNullException>("reader", () => finder.Find(null!, go, "Go"));
        Assert.Throws<ArgumentNullException>("methodName", () => finder.Find(reader, go, null!));
    }

    private sealed class Marks(bool marked) : IAttributeFinder
    {
        public CustomAttribute? Find(MetadataReader reader, CustomAttributeHandleCollection attributes, string typeName)
        {
            Assert.Equal("System.Diagnostics.DebuggerNonUserCodeAttribute", typeName);
            return marked ? default(CustomAttribute) : null;
        }
    }
}
