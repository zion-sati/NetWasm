// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Pipeline.Barebones;

internal interface IBarebonesModuleOptimizer
{
    // The finished module: validated, and optimized at the level the options name. One with exceptions loses the clean-ups around
    // calls of functions that turn out to throw none.
    byte[] Optimize(byte[] module, CompilerOptions options, bool exceptions);
}
