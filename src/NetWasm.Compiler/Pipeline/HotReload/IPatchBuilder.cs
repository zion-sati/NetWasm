// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Pipeline.HotReload;

internal interface IPatchBuilder
{
    // The patch for a program that runs the last compile's module, or null where only a new start gives it the edit.
    // The module is the one before it is given its function table.
    byte[]? Build(ModuleCompilationResult module);
}
