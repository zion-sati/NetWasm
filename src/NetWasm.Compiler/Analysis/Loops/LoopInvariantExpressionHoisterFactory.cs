// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops.InvariantExpressions;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

internal static class LoopInvariantExpressionHoisterFactory
{
    public static ILoopInvariantExpressionHoister Create(
        ICalledMethodResolver calledMethods,
        IRuntimeIntrinsicRegistry intrinsics,
        IPureMathCallClassifier pureCalls,
        IMethodBranchLayoutReader layouts,
        IRoslynLoopFinder loops,
        IHandlerInstructionFinder handlers,
        ISkippableLoopInstructionFinder skippable,
        IWrittenSlotFinder writtenSlots,
        bool enabled) =>
        new LoopInvariantExpressionHoister(
            layouts,
            loops,
            handlers,
            skippable,
            writtenSlots,
            new InvariantExpressionReader(new ExpressionStepper(calledMethods, new InvariantCallClassifier(intrinsics, pureCalls))),
            new InvariantExpressionMover(),
            new AddressTakenVariableFinder(),
            enabled);
}
