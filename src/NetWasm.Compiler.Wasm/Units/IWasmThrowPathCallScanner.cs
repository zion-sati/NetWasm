// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;

namespace NetWasm.Compiler.Wasm.Units;

internal interface IWasmThrowPathCallScanner
{
    // The function indices, imports counted, that a body calls only on its way to a throw: every path on from each of
    // their calls reaches an unreachable, throw, throw_ref or rethrow before the function returns. Throws
    // InvalidDataException for an instruction it cannot decode.
    IReadOnlySet<uint> Callees(ReadOnlySpan<byte> body);
}
