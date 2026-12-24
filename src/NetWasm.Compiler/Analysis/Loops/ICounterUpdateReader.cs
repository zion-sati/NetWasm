// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Loops;

internal interface ICounterUpdateReader
{
    // A counted loop's one update of its counter, which no branch enters part way through: the update's first instruction,
    // its store, and the constant c > 0 it steps by (widened for a native int counter); null when the loop has none where
    // this reader looks.
    (int Load, int Store, int Step)? Read(ByRefLoop loop, int counter);
}
