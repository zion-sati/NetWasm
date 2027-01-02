// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Raw;

public interface IModuleInterfaceIdWriter
{
    /// <summary>Returns a module with the id of its interface, in place of an id it had.</summary>
    byte[] Write(byte[] coreModule, string id);
}
