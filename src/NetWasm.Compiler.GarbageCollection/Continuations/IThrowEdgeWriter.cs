// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.GarbageCollection.Continuations;

internal interface IThrowEdgeWriter
{
    // Adds the edges an exception thrown in the block may take: the search through its catches and filters, then the
    // unwind through the cleanups to the handler found or out of the method.
    void Write(ExceptionFlow flow, BasicBlock block);
}
