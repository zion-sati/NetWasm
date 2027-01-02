// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Layout;

// What a core module declares of its one memory: 64-bit addresses, whether several threads share it, and the bytes it has from
// its start on, since a memory only grows.
public sealed record WasmLinearMemory(bool Is64, bool IsShared, ulong MinimumBytes);
