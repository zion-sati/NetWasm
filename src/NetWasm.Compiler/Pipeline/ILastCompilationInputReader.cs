// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Pipeline;

internal interface ILastCompilationInputReader
{
    // Null when the compile keeps no units.
    LastCompilationInputs? Read(CompilerOptions options);
}
