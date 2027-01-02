// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.Keeping;

internal interface IKeptCompileWriter
{
    // Keeps the compile for the next one of its directory. The module is made by now, so a compile that cannot be kept only warns.
    void Write(string directory, Func<UnitKeptCompile> compile);
}
