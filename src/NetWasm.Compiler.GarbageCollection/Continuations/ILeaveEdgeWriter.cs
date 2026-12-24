// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.GarbageCollection.Continuations;

internal interface ILeaveEdgeWriter
{
    // Replaces the normal edges of a block that ends in a leave with the leave's route through the cleanups it exits.
    void Write(ExceptionFlow flow, BasicBlock block);
}
