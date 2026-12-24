// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.TypeNames;

namespace NetWasm.Compiler.Metadata.Tests.TypeNames;

public sealed class TypeReferenceIdentityReaderTests
{
    private static readonly AssemblyIdentity Source = new("Source");

    [Fact]
    public void AReferenceIsNamedInItsScope()
    {
        TypeReferenceHandle other = default, nested = default, local = default, global = default;
        using var metadata = TypeNameFixture.Read(builder =>
        {
            var assembly = builder.AddAssemblyReference(builder.GetOrAddString("Other"), new Version(1, 0), default, default, default, default);
            other = builder.Refer(assembly, "Example", "Outer");
            nested = builder.Refer(other, "", "Inner");
            local = builder.Refer(MetadataTokens.EntityHandle(1), "Example", "Local");
            global = builder.Refer(assembly, "", "Global");
        });
        var reader = metadata.GetMetadataReader();

        Assert.Equal([(new("Other"), "Example.Outer"), (new("Other"), "Example.Outer+Inner"), (Source, "Example.Local"), (new("Other"), "Global")],
            new[] { other, nested, local, global }.Select(handle => new TypeReferenceIdentityReader().Read(reader, handle, Source)));
    }

    [Fact]
    public void AReaderIsRequired() =>
        Assert.Throws<ArgumentNullException>("reader", () => new TypeReferenceIdentityReader().Read(null!, default, Source));
}
