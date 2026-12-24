// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Wasm.Units;

// Counts a body's loops as the operand scanner decodes it, so a loop opcode's byte inside an operand is not one.
internal sealed class WasmLoopCounter : IWasmLoopCounter
{
    private const byte Loop = 0x03;

    public int Count(ReadOnlySpan<byte> body)
    {
        var operands = ImmutableArray.CreateBuilder<WasmIndexOperand>();
        var count = 0;
        for (var position = WasmBodyReader.AtCode(body).Position; position < body.Length;)
        {
            if (body[position] == Loop) count++;
            position = WasmInstructionDecoder.Next(body, position, operands);
            operands.Clear();
        }
        return count;
    }
}
