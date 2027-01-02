// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Raw;

public interface IModuleInterfaceSectionReader
{
    /// <summary>The id of a module's interface, or null for a module without one.</summary>
    string? Read(byte[] coreModule);
}
