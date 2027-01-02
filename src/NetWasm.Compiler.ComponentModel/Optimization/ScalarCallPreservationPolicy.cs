// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Optimization;

public enum ScalarCallPreservationPolicy
{
    Disabled,
    // Floating-point locals only: no floating-point register keeps its value across a call, and some integer registers do.
    FloatingPoint,
    // Floating-point and 64-bit integer locals.
    Conservative,
}
