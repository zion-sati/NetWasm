// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Wasm.Units;

// Counts a body's loops as the operand scanner decodes it, so a loop opcode's byte inside an operand is not one.
internal sealed class WasmLoopCounter : IWasmLoopCounter
{
    public int Count(ReadOnlySpan<byte> body) => WasmIndexOperandScanner.CountLoops(body);
}
