// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.Assemblies.StructStubs;

// Lays the native stub of the delegate type whose Invoke has the token, if it is one a native function can stand behind.
internal interface IDelegateStubLayer
{
    void Lay(AssemblyDefinitions definitions, int token, INativeStructSource structs);
}
