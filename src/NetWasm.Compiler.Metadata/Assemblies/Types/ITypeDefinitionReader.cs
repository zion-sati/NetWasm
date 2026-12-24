// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection.Metadata;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.Assemblies.Types;

// Reads a type definition's model, given its members.
internal interface ITypeDefinitionReader
{
    TypeDefinitionModel Read(AssemblyDefinitionTables tables, TypeDefinitionHandle handle, ImmutableArray<FieldDefinitionModel> fields,
        ImmutableArray<EntityKey> methods);
}
