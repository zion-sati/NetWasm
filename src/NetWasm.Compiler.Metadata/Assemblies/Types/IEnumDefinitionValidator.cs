// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.Assemblies.Types;

// Rejects an assembly with an enum that does not keep its value in one field.
internal interface IEnumDefinitionValidator
{
    void Validate(MetadataReader reader, string path);
}
