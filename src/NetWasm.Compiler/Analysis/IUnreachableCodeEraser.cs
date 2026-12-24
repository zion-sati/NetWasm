// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IUnreachableCodeEraser
{
    // The body with the instructions no path reaches erased, or the body itself when it holds none.
    CilMethodBody Erase(CilMethodBody body, ControlFlowGraph graph);
}
