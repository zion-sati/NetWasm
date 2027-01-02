// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.Inputs.Definitions;

internal interface IGenericDefinitionReader
{
    // The type a specification instantiates; nil for an array, a pointer or a parameter.
    EntityHandle Read(MetadataReader reader, TypeSpecificationHandle specification);
}
