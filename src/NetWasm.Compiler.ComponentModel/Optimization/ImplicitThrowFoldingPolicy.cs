// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Optimization;

public enum ImplicitThrowFoldingPolicy
{
    // Each failed check passes managed.throw its exception kind's tag where it fails.
    Disabled,
    // Each function's failed checks outside a try_table branch to one block per exception kind at the function's end,
    // which calls that kind's throw function: one with no argument (ImplicitThrowFolder).
    SharedBlocks,
}
