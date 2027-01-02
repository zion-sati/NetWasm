// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.CheckedAccesses;

internal enum MemoryAccessKind
{
    // One address, and the bytes at it.
    Scalar,

    // memory.fill: a destination and a length.
    Fill,

    // memory.copy: a destination, a source and a length.
    Copy,

    // memory.init: a destination and a length, and a source in a data segment.
    Initialize,
}

// What an instruction that accesses memory does, without its offset. Two instructions of the same shape need the same
// check. Opcode is the instruction's prefix byte times 256 plus its number, or its one byte; Lane is the lane a lane load
// or store names; Segment the data segment memory.init reads.
internal readonly record struct MemoryAccessShape(
    int Opcode, MemoryAccessKind Kind, int Size, CliValueKind Value, CliValueKind Result, int Lane = -1, int Segment = -1);
