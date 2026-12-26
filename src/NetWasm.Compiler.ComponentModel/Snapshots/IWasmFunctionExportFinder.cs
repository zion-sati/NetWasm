// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Snapshots;

public interface IWasmFunctionExportFinder
{
    /// <summary>Whether the core module exports a function under the name.</summary>
    bool Finds(byte[] coreModule, string name);
}
