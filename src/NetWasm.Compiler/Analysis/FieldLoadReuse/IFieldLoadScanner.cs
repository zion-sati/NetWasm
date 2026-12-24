// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.FieldLoadReuse;

internal interface IFieldLoadScanner
{
    // Reads what limits the reuse.
    FieldLoadScan Scan(CilMethodBody body, ControlFlowGraph graph, ExceptionalFlow flow);
}
