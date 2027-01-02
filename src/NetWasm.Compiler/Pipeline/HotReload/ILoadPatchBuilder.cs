// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Pipeline.HotReload;

internal interface ILoadPatchBuilder
{
    // The patch for a program that starts from the base, applied before any of its code runs; null where the module is a base.
    // The module is the one before it is given its function table.
    byte[]? Build(ModuleCompilationResult module);
}
