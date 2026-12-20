// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Optimization;

public enum TailRecursionEliminationPolicy
{
    Disabled,
    // A static method's call of itself in tail position becomes stores of its arguments and a branch back to its start.
    SelfTailCalls,
}
