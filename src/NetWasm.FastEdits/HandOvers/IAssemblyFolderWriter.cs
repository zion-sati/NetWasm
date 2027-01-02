// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.FastEdits.Compilation;

namespace NetWasm.FastEdits.HandOvers;

internal interface IAssemblyFolderWriter
{
    // Makes the folder, with the assembly and its symbols in it. Only the user can open them.
    void Write(string folder, string assemblyName, EmittedAssembly assembly);
}
