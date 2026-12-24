// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.Assemblies.Fields;

// Reads a field's marshalling descriptor.
internal interface IFieldMarshallingReader
{
    FieldMarshalling Read(MetadataReader reader, FieldDefinition field);
}
