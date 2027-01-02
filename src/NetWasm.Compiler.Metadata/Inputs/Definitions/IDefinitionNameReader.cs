// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.Inputs.Definitions;

internal interface IDefinitionNameReader
{
    // A type's, method's, field's, property's or event's name in the image, and the type it is or belongs to.
    (string Name, TypeDefinitionHandle Type) Read(MetadataReader reader, EntityHandle definition);
}
