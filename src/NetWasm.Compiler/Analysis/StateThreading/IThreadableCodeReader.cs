// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.StateThreading;

internal interface IThreadableCodeReader
{
    // Walks the whole method, so it is read once for all its states.
    ThreadableCode Read(ControlFlowGraph graph);
}
