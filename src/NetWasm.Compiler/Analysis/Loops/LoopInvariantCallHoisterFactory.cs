// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Analysis.Loops.InvariantCalls;

namespace NetWasm.Compiler.Analysis.Loops;

internal static class LoopInvariantCallHoisterFactory
{
    public static LoopInvariantCallHoister Create(
        ICalledMethodResolver calledMethods,
        IPureMathCallClassifier pureCalls,
        IMethodBranchLayoutReader layouts,
        IRoslynLoopFinder loops,
        IWrittenSlotFinder writtenSlots,
        bool enabled) =>
        new(
            new PureCallResolver(calledMethods, pureCalls),
            layouts,
            loops,
            new BranchLandingCounter(),
            new LoopCallHoister(
                writtenSlots,
                new MovableCallFinder(
                    new PureCallResolver(calledMethods, pureCalls),
                    new CallWindowFinder(new WindowOperandRefuser(new StackKindReader(calledMethods)))),
                new OutermostCallSelector(),
                new CallMover(new WindowCopier())),
            new AddressTakenVariableFinder(),
            enabled);
}
