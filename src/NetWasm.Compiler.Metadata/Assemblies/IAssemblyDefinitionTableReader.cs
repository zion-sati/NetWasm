// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.Assemblies;

// Reads what an assembly's definitions share, in one pass over each table.
internal interface IAssemblyDefinitionTableReader
{
    AssemblyDefinitionTables Read(MetadataReader reader, AssemblyIdentity identity, AssignedDefinitions known, AssemblyIdentityAliases aliases);
}
