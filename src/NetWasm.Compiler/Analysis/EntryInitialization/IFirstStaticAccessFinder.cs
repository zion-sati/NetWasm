// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.EntryInitialization;

internal interface IFirstStaticAccessFinder
{
    // For each block, the static field access every path from its start reaches first with nothing observable before
    // it, among those that may still run an initializer; null where there is none.
    IReadOnlyList<CilInstruction?> Find(ControlFlowGraph graph, DepthFirstWalk walk, EntryInitializationState state);
}
