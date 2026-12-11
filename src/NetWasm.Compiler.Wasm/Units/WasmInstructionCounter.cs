// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Wasm.Units;

// Counts a body's instructions as the operand scanner decodes them, so it covers the same instruction set.
internal sealed class WasmInstructionCounter : IWasmInstructionCounter
{
    public int Count(ReadOnlySpan<byte> body) =>
        WasmIndexOperandScanner.Decode(body, ImmutableArray.CreateBuilder<WasmIndexOperand>());
}
