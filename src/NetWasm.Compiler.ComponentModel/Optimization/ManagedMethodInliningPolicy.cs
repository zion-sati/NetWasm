// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Optimization;

public enum ManagedMethodInliningPolicy
{
    Disabled,
    // Inlines small callees as .NET's JIT does; trades code size for speed.
    Speed,
    // Inlines callees marked AggressiveInlining, as they ask, plus field accessors, which inlining only shrinks, callees of at most 16 IL
    // bytes that neither allocate nor throw, which .NET's JIT always inlines, and the small,
    // leaf and loop-body callees of calls inside loops: the calls that run repeatedly. Also a value type's methods
    // called on a local, as a foreach calls its enumerator's, where inlining all of them frees the local from memory.
    // Most of Speed's gain at a fraction of its code growth.
    Loops,
}
