// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;

namespace NetWasm.Compiler.Wasm.Units;

internal interface IUnitWrittenPieces
{
    // What was taken so far, in order.
    IReadOnlyList<ReadOnlyMemory<byte>> Pieces { get; }
}
