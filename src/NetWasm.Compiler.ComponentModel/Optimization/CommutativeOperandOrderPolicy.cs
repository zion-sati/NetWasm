// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Optimization;

public enum CommutativeOperandOrderPolicy
{
    Disabled,
    // After the last wasm-opt pass, the operands of each i32 and i64 add, mul, and, or and xor are ordered by the local
    // each reads or tees, lower first, where swapping them is unobservable (WasmCommutativeOperandOrder), so equal
    // values computed with a tee and with a get of the same local are one value to the engine.
    ByLocal,
}
