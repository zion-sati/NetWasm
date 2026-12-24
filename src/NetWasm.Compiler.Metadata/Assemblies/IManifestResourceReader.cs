// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.Assemblies;

// Reads the resources embedded in an image's resources directory: each a little-endian length and its bytes at its
// offset. A linked resource, or one in another file, is not embedded.
internal interface IManifestResourceReader
{
    ImmutableArray<ManifestResourceData> Read(PEReader image, MetadataReader reader);
}
