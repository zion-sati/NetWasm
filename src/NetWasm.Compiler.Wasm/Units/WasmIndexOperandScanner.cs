// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Wasm.Units;

internal sealed class WasmIndexOperandScanner : IWasmIndexOperandScanner
{
    public ImmutableArray<WasmIndexOperand> Scan(ReadOnlySpan<byte> body)
    {
        var operands = ImmutableArray.CreateBuilder<WasmIndexOperand>();
        var position = WasmBodyReader.AtCode(body).Position;
        while (position < body.Length) position = WasmInstructionDecoder.Next(body, position, operands);
        return operands.ToImmutable();
    }
}
