// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;

namespace NetWasm.Compiler.Wasm.Units;

internal interface IUnitFileWriter
{
    // Writes a file in one sequential pass beside its name and moves it into place, so a reader never sees part of it.
    void Write(string path, Action<Stream> write);
}
