// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.Assemblies;

internal sealed class ManifestResourceReader : IManifestResourceReader
{
    public ImmutableArray<ManifestResourceData> Read(PEReader image, MetadataReader reader)
    {
        ArgumentNullException.ThrowIfNull(image);
        ArgumentNullException.ThrowIfNull(reader);
        var resources = ImmutableArray.CreateBuilder<ManifestResourceData>();
        // A managed assembly has a CLI header: its metadata was read through it.
        var directory = image.PEHeaders.CorHeader!.ResourcesDirectory;
        foreach (var handle in reader.ManifestResources)
        {
            var resource = reader.GetManifestResource(handle);
            if (!resource.Implementation.IsNil || directory is not { Size: > 0 } section) continue;
            var data = image.GetSectionData(section.RelativeVirtualAddress);
            var content = data.GetReader((int)resource.Offset, section.Size - (int)resource.Offset);
            var length = content.ReadInt32();
            resources.Add(new(reader.GetString(resource.Name), content.ReadBytes(length)));
        }
        return resources.ToImmutable();
    }
}
