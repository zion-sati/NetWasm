// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// A value the instruction at Offset stores, passes or returns where an integer type of fewer than 32 bits is declared:
// the one in StackIndex of its entry stack, counted from the bottom, which Conversion truncates to that type.
internal sealed record NarrowingCoercion(int Offset, int StackIndex, CilOperand.NumericConversion Conversion);

internal interface INarrowingCoercionFinder
{
    // Each value stored to a local or argument, passed as an argument or returned where a narrow integer type is
    // declared that may hold more than that type's values.
    IReadOnlyList<NarrowingCoercion> Find(ValidatedControlFlowGraph validated);
}
