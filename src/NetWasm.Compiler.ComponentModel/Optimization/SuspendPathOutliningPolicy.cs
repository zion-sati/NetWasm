// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Optimization;

public enum SuspendPathOutliningPolicy
{
    // An await's suspension runs in its method's function, which keeps the registers and frame room it needs.
    Disabled,
    // Each await's suspension, from its start to the method's return, runs in a function of its own, which the method
    // calls (WasmFunctionOutliner): the method keeps no registers or frame room for it.
    Outlined,
}
