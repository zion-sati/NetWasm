// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.Assemblies.StructStubs;

// Creates the source of an assembly's own structs.
internal interface IAssemblyStructSourceFactory
{
    IAssemblyStructSource Create(AssemblyDefinitions definitions);
}
