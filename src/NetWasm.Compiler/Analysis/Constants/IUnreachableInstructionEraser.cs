// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

internal interface IUnreachableInstructionEraser
{
    // The body with each instruction of a block that no path from the entry or a handler reaches made a nop, except
    // the branches and terminators that keep the blocks apart; the body itself when no such block holds another.
    CilMethodBody Erase(CilMethodBody body, ControlFlowGraph graph);
}
