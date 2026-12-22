// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ControlFlow.Structuring;

// Decides whether an else-if chain is short enough for its ordering comparisons to hold the arm where they hold.
internal interface IOrderedChainNestingPolicy
{
    bool Nests(int links);
}
