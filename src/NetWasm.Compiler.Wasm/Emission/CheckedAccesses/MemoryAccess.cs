// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Emission.CheckedAccesses;

// An instruction of a body that accesses memory: its bytes [Start, End), its constant offset, and how many calls the
// body makes before it.
internal readonly record struct MemoryAccess(int Start, int End, MemoryAccessShape Shape, ulong Offset, int CallsBefore);
