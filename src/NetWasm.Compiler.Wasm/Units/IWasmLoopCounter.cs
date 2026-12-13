// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Wasm.Units;

internal interface IWasmLoopCounter
{
    // Counts the loops a function body's code opens, nested ones included. Throws InvalidDataException for an
    // instruction it cannot decode.
    int Count(ReadOnlySpan<byte> body);
}
