// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.PortableExecutable;

namespace NetWasm.Compiler.Metadata.Assemblies;

// Reads every type, field, method and property an assembly defines.
internal interface IAssemblyDefinitionReader
{
    AssemblyDefinitions Read(PEReader image, AssemblyDefinitionTables tables);
}
