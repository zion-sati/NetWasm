// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.Assemblies.StructStubs;

// Lays out the stub of an unmanaged calli signature, by its row, that takes runtime marshalling.
internal interface IFunctionPointerStubLayer
{
    void Lay(AssemblyDefinitions definitions, int row, INativeStructSource structs);
}
