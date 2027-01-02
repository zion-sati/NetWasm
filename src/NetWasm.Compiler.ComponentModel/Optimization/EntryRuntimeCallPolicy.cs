// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Optimization;

public enum EntryRuntimeCallPolicy
{
    // Each call of an entry calls the runtime's start and its safepoint, which find that they have nothing to do.
    Always,
    // An entry the host calls again and again asks both first, in its own code, and calls them only when they have.
    WhenNeeded,
}
