// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.Assemblies.StructStubs;

// Lays out the stub of a P/Invoke whose struct positions take runtime marshalling.
internal interface INativeStructStubLayer
{
    void Lay(AssemblyDefinitions definitions, int token, INativeStructSource structs);
}
