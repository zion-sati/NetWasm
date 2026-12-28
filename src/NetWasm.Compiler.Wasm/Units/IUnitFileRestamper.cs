// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Wasm.Units;

internal interface IUnitFileRestamper
{
    // Makes a kept file one of another compile with the same content. False where it is not of the first one, or something holds it.
    bool Restamp(string path, Guid from, Guid to);
}
