// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Ranges;

internal interface IRangeCalculator
{
    // The range an arithmetic, bitwise, comparison or conversion instruction pushes, its operands popped; null, the
    // stack left as it was, for an instruction this does not follow.
    IntegerRange? Calculate(CilInstruction instruction, ImmutableList<RangeValue>.Builder stack, CliValueKind kind,
        ValidatedControlFlowGraph controlFlow);
}
