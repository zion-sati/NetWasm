// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.Assemblies.StructStubs;

// Lays out an assembly's struct stubs, and records those that need another assembly's structs.
internal interface IAssemblyStructStubLayer
{
    void Lay(AssemblyDefinitions definitions, IAssemblyStructSource structs, bool disablesRuntimeMarshalling);
}
