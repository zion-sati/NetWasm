// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Wasm.Units;

internal interface IWasmInstructionCounter
{
    // Counts the instructions of a function body's code, without the end and else that close and divide blocks, as
    // Binaryen counts a function's expressions. Throws InvalidDataException for an instruction it cannot decode.
    int Count(ReadOnlySpan<byte> body);
}
