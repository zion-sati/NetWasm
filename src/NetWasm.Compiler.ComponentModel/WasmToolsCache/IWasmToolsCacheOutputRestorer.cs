// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.WasmToolsCache;

internal interface IWasmToolsCacheOutputRestorer
{
    bool Restore(string? outputPath, byte[]? output);
}
