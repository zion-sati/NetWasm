// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Wasm.Units;

// Counts a body's instructions as the operand scanner decodes them, so it covers the same instruction set.
internal sealed class WasmInstructionCounter : IWasmInstructionCounter
{
    private const byte Else = 0x05;
    private const byte End = 0x0B;

    public int Count(ReadOnlySpan<byte> body)
    {
        var operands = ImmutableArray.CreateBuilder<WasmIndexOperand>();
        var count = 0;
        for (var position = WasmBodyReader.AtCode(body).Position; position < body.Length;)
        {
            if (body[position] is not (Else or End)) count++;
            position = WasmInstructionDecoder.Next(body, position, operands);
            operands.Clear();
        }
        return count;
    }
}
