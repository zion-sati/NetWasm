// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.WasmToolsCache;

// A kept result, and the bytes of the output file the command wrote, when it wrote one.
internal sealed record WasmToolsCacheEntry(ToolResult Result, byte[]? Output);
