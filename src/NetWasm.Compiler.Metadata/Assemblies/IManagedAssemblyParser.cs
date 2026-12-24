// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.Assemblies;

// Reads an assembly image; one that is not a valid managed assembly is a diagnostic naming its path.
internal interface IManagedAssemblyParser
{
    ManagedAssembly Parse(string path, byte[] image, AssemblyIdentityAliases assemblyIdentityAliases);
}
