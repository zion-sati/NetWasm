// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Optimization;

// An internal qualification mode, never a default: whether the code the optimizer emits checks its own soundness. It
// changes no optimization.
public enum ManagedCheckedMode
{
    Disabled,
    // Each check a proof removed is emitted, and stops the program where it fails.
    Proofs,
    // Those checks, and the runtime checks each access to memory: one outside live memory stops the program, whatever
    // removed its check. Needs the runtime's stress build.
    Memory,
}
