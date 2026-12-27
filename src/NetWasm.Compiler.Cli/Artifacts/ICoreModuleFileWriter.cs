// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Cli.Artifacts;

internal interface ICoreModuleFileWriter
{
    /// <summary>Writes the compiled module, or what the module there is needs to become it.</summary>
    void Write(string coreModulePath, ManagedModuleCompilation compilation);
}
