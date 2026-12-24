// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Constants;

namespace NetWasm.Compiler.Analysis.Loops;

internal interface ILoopFinishReaderFactory
{
    // The loop finish reader for a program whose calls the resolver resolves.
    ILoopFinishReader Create(ICalledMethodResolver calledMethods);
}

// The loop finish reader with the finite loop proof and the compared ranges by stack kind alone, as the method optimizer
// and the whole-program effect-free method finder both read loops.
internal sealed class LoopFinishReaderFactory : ILoopFinishReaderFactory
{
    public ILoopFinishReader Create(ICalledMethodResolver calledMethods)
    {
        ArgumentNullException.ThrowIfNull(calledMethods);
        var slots = new SlotAccessReader();
        var integers = new IntegerConstantReader();
        var operandPairs = new OperandPairReader(integers);
        return new LoopFinishReader(
            new FiniteLoopProver(new LoopWriteSummarizer(slots), new LoopExitTestReader(operandPairs),
                new CounterStepReader(operandPairs, integers, slots), integers, slots, new SlotDeclaredTypeReader(new ArgumentTypeReader())),
            new ComparedValueRangesFactory(
                IntegerRangeAnalysisFactory.Create(new StackEffectResolver(calledMethods), NoDeclaredValueRanges.Instance)));
    }
}
