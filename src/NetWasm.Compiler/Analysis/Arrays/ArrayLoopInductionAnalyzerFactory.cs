// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Arrays;

internal interface IArrayLoopInductionAnalyzerFactory
{
    // The counted loop analyzer over the given dominance analysis.
    IArrayLoopInductionAnalyzer Create(IControlFlowDominanceAnalyzer dominance);
}

// The analyzer with a natural loop finder over the same dominance analysis and the shared loop readers.
internal sealed class ArrayLoopInductionAnalyzerFactory : IArrayLoopInductionAnalyzerFactory
{
    public IArrayLoopInductionAnalyzer Create(IControlFlowDominanceAnalyzer dominance)
    {
        ArgumentNullException.ThrowIfNull(dominance);
        var integers = new IntegerConstantReader();
        var operands = new OperandPairReader(integers);
        return new ArrayLoopInductionAnalyzer(new ControlFlowNaturalLoopAnalyzer(dominance), dominance, new LoopMethodBuilder(),
            new LoopExitTestReader(operands), new CounterStepReader(operands, integers, new SlotAccessReader()));
    }
}
