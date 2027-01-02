// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Optimization;

// When a dispatched call stores its roots only on the way to the methods that may collect.
public enum IdleTargetPolicy
{
    // Where one of its methods may: the code that stores them is there once.
    OneCollectingTarget,
    // Where any may: each has its own copy of that code.
    SeveralCollectingTargets,
}
