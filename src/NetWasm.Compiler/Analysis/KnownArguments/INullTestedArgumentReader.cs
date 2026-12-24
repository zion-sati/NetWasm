// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.KnownArguments;

internal interface INullTestedArgumentReader
{
    // The argument whose value the branch that ends the block tests for null: loaded, copied by dup, or stored to one
    // local in the same block and loaded from it. A local whose address the body takes doesn't count.
    int? Read(ValidatedControlFlowGraph validated, StackSlotOrigins origins, int block, IReadOnlySet<int> addressedLocals);
}
