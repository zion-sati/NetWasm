// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Optimization;

// What the compiler itself optimizes for. wasm-opt has a level of its own for each of the seven a project can pick;
// the compiler does one of three things.
public enum ManagedOptimizationMode
{
    // The development loop, judged on compile speed: nothing is optimized.
    Development,
    // Speed first, at a cost in size.
    Speed,
    // Size and speed weighed together.
    Size,
}
