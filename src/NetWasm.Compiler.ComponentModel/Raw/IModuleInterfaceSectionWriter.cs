// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Raw;

public interface IModuleInterfaceSectionWriter
{
    /// <summary>Adds the id of the module's interface to the module's file.</summary>
    void Write(string modulePath, ModuleHostInterface host);
}
