// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Pipeline;

internal interface ICompilationInputLoader
{
    // The inputs kept in a directory, or null if it has none.
    LastCompilationInputs? Load(string directory);
}
