// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Optimization;

public enum LoopValueHoldingPolicy
{
    Disabled,
    // After the last wasm-opt pass, what an innermost loop stores at an address it never changes is kept in a local too,
    // which the loop's loads of that address read (WasmHeldValuePlanner), so no step waits for the store of the one before.
    InnermostLoops,
    // The same, but only where no load outside memory loses its trap: the loop's first instructions load the value, or
    // the code in front of it loaded or stored it. A barebones program that ran out of stack learns it by that trap.
    InnermostLoopsKeepingTraps,
}
