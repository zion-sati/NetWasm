// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Fusion.Paths;

internal interface IJoinedValueUseFinder
{
    // The index of the last instruction, of those from the join to the limit, that uses the value on top of the stack at
    // the join or one made of it that is as good as it: a copy, or the interface a call given it returns.
    int FindLast(ValidatedControlFlowGraph validated, int join, int limit);
}
