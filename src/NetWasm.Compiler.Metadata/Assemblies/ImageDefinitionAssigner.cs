// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.Assemblies;

/// <summary>A compile that starts from nothing knows every definition by its image's token and name.</summary>
internal sealed class ImageDefinitionAssigner : IDefinitionAssigner
{
    public AssignedDefinitions Assign(AssemblyIdentity assembly, PEReader image, MetadataReader reader) => AssignedDefinitions.Image;
}
