// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Layout;

// What a core module declares of its one memory: 64-bit addresses, and whether several threads share it.
public sealed record WasmLinearMemory(bool Is64, bool IsShared);
