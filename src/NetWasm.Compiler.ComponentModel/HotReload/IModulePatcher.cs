// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.HotReload;

public interface IModulePatcher
{
    /// <summary>
    /// The module with the patch, in an array of its own; every other byte of every other section as it was. None where the module
    /// cannot be read or has no function at a body's position.
    /// </summary>
    byte[]? Patch(byte[] application, ModulePatch patch);
}
