// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Layout;

public enum WasmHeldValueGuard
{
    // The loop starts with this load, so it traps in front of the loop where it did in it, or the place lies in every memory of
    // the module, so it never does.
    None,
    // The value is zero where the place does not lie in a memory with 32-bit addresses: this load cannot trap.
    Memory32,
    // The same with 64-bit addresses.
    Memory64,
}
