// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.TypeNames;

namespace NetWasm.Compiler.Metadata.Tests.TypeNames;

public sealed class TypeDefinitionNameReaderTests
{
    [Fact]
    public void ANestedTypeHasItsOutermostTypesNamespace()
    {
        TypeDefinitionHandle outer = default, inner = default, innermost = default, global = default;
        using var metadata = TypeNameFixture.Read(builder =>
        {
            outer = builder.Define("Example", "Outer");
            inner = builder.Define("", "Inner", declaring: outer);
            innermost = builder.Define("", "Innermost", declaring: inner);
            global = builder.Define("", "Global");
        });
        var reader = metadata.GetMetadataReader();

        Assert.Equal([("Example", "Outer"), ("Example", "Outer+Inner"), ("Example", "Outer+Inner+Innermost"), ("", "Global")],
            new[] { outer, inner, innermost, global }.Select(handle => new TypeDefinitionNameReader().Read(reader, DefinitionNames.Image, handle)));
    }

    [Fact]
    public void AReaderIsRequired() =>
        Assert.Throws<ArgumentNullException>("reader", () => new TypeDefinitionNameReader().Read(null!, DefinitionNames.Image, default));

    // A nested type's name is in its members' types' names.
    [Fact]
    public void ARenamedTypeRenamesWhatItDeclares()
    {
        TypeDefinitionHandle outer = default, inner = default;
        using var metadata = TypeNameFixture.Read(builder =>
        {
            outer = builder.Define("Example", "<>c__DisplayClass5_0");
            inner = builder.Define("", "<<Run>b__0>d", declaring: outer);
        });
        var names = new DefinitionNames(new Dictionary<int, string> { [MetadataTokens.GetToken(outer)] = "<>c__DisplayClass4_0" });

        Assert.Equal(("Example", "<>c__DisplayClass4_0+<<Run>b__0>d"), new TypeDefinitionNameReader().Read(metadata.GetMetadataReader(), names, inner));
        Assert.Throws<ArgumentNullException>("names", () => new TypeDefinitionNameReader().Read(metadata.GetMetadataReader(), null!, inner));
    }
}
