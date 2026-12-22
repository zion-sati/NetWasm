// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.Assemblies.StructStubs;

// Lays out the struct stubs of an assembly that need other assemblies' structs, once every assembly is read.
internal interface ICrossAssemblyStructStubLayer
{
    void Lay(AssemblyDefinitions definitions, INativeStructSource compilation);
}
