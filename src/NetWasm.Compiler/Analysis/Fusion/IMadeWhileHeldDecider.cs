// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Fusion;

internal interface IMadeWhileHeldDecider
{
    // Whether the object may be made again while the local still holds the one made before.
    bool IsMadeWhileHeld(ControlFlowGraph graph, NullOrObjectLocal local);
}
