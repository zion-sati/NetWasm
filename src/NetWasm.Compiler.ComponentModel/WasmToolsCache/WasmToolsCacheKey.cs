// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.WasmToolsCache;

// What one cacheable command is kept under: its key, the file its entry is in, and the file it writes its output to, if any.
internal sealed record WasmToolsCacheKey(string Key, string EntryPath, string? OutputPath);
