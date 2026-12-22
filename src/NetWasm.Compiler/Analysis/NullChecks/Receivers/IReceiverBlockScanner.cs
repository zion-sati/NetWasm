// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.NullChecks.Receivers;

internal interface IReceiverBlockScanner
{
    // Proves what one block's accesses can be from what it holds, and records what it leaves.
    void Scan(ValidatedControlFlowGraph controlFlow, BasicBlock block, ReceiverScan scan);
}
