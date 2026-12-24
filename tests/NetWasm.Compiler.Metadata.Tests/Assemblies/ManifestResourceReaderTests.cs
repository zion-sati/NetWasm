// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.IO;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using Microsoft.CodeAnalysis;
using NetWasm.Compiler.Metadata.Assemblies;

namespace NetWasm.Compiler.Metadata.Tests.Assemblies;

public sealed class ManifestResourceReaderTests
{
    [Fact]
    public void AnEmbeddedResourceIsItsBytesAndALinkedOneIsNone()
    {
        using var assembly = CompiledAssembly.Of("public class Empty { }", resources:
        [
            new ResourceDescription("first", () => new MemoryStream([1, 2, 3]), isPublic: true),
            new ResourceDescription("second", () => new MemoryStream([4]), isPublic: false),
            new ResourceDescription("linked", "linked.bin", () => new MemoryStream([5]), isPublic: true),
        ]);
        var reader = new ManifestResourceReader();

        var resources = reader.Read(assembly.Image, assembly.Reader);

        Assert.Equal(["first", "second"], resources.Select(resource => resource.Name));
        Assert.Equal([[1, 2, 3], [4]], resources.Select(resource => resource.Data.ToArray()));
        Assert.Throws<ArgumentNullException>("image", () => reader.Read(null!, assembly.Reader));
        Assert.Throws<ArgumentNullException>("reader", () => reader.Read(assembly.Image, null!));
    }

    [Fact]
    public void AnImageWithoutAResourcesDirectoryHasNone()
    {
        var builder = new MetadataBuilder();
        builder.AddModule(0, builder.GetOrAddString("A.dll"), builder.GetOrAddGuid(Guid.NewGuid()), default, default);
        builder.AddManifestResource(ManifestResourceAttributes.Public, builder.GetOrAddString("missing"), default, 0);
        var content = new BlobBuilder();
        new ManagedPEBuilder(new(imageCharacteristics: Characteristics.Dll), new(builder), new BlobBuilder()).Serialize(content);
        using var image = new PEReader(new MemoryStream(content.ToArray()));

        Assert.Empty(new ManifestResourceReader().Read(image, image.GetMetadataReader()));
    }
}
