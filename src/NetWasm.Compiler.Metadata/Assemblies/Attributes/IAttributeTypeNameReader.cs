// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.Assemblies.Attributes;

// Reads the full name of a custom attribute's type from its constructor; null for a constructed generic attribute, which is
// none of the compiler's declarations.
internal interface IAttributeTypeNameReader
{
    string? Read(MetadataReader reader, EntityHandle constructor);
}
