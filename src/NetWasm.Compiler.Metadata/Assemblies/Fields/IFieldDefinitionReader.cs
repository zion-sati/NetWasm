// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.Assemblies.Fields;

// Reads a field definition's model.
internal interface IFieldDefinitionReader
{
    FieldDefinitionModel Read(AssemblyDefinitionTables tables, EntityKey declaringType, FieldDefinitionHandle handle);
}
