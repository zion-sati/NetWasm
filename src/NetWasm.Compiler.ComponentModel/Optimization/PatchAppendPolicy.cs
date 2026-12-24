// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Optimization;

// What a compile the early cutoff serves may add to the last compile's module, beside the edited methods' new bodies.
public enum PatchAppendPolicy
{
    // Nothing: the module it patches equals a full compile's.
    Nothing,

    // What the edited methods need and the module does not have (hot reload): it goes after what the module has, whose
    // indices and addresses a running program keeps. What an edited method no longer needs stays.
    Missing,
}
