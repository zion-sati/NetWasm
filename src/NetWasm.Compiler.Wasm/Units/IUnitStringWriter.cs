// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Units;

internal interface IUnitStringWriter
{
    // Writes a string where the writer is; the reader of the encoding needs the IUnitStringReader that matches.
    void Write(UnitModelWriter writer, string value);
}
