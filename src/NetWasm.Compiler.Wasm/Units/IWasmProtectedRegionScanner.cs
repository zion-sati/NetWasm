// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;

namespace NetWasm.Compiler.Wasm.Units;

internal interface IWasmProtectedRegionScanner
{
    // What a function body's code says about its protected regions and its calls in loops. Throws
    // InvalidDataException for an instruction it cannot decode.
    WasmProtectedRegionFacts Scan(ReadOnlySpan<byte> body);
}

// Whether the body opens a try_table, and the function indices, imports counted, it calls (call or return_call) inside
// a loop it opens and inside an arm of an if it opens.
internal sealed record WasmProtectedRegionFacts(
    bool HoldsTryTable, IReadOnlySet<uint> CalledInLoops, IReadOnlySet<uint> CalledInArms);
