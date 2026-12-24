// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Optimization;

// Whether a loop that provably finishes and whose work nothing after it reads, which cannot throw or write outside
// its method's locals, is removed.
public enum DeadLoopDeletionPolicy
{
    Disabled,
    FiniteLoops,
}
