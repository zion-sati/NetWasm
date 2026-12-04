// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Optimization;

// Where a versioned loop's original runs when the test ahead of its copy fails.
public enum LoopVersionPlacementPolicy
{
    // Beside the copy, in the same function.
    InFunction,
    // In the method's loop twin (LoopTwins) where the tests run before anything the method does: the method's function
    // keeps only the copy, so the engine does not allocate registers for two loops that share their inputs (on x64,
    // Wasmtime 50 runs a span indexer's copy in 12 instructions an element beside the original and 9 alone). One more
    // function per such method, so the speed presets only.
    MethodTwin,
}
