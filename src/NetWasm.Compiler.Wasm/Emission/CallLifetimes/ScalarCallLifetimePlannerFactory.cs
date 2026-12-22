// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Wasm.Emission.CallLifetimes.Planning;

namespace NetWasm.Compiler.Wasm.Emission.CallLifetimes;

// Composes the planner from the actors that find its candidates, its loops, its flow and its calls.
internal static class ScalarCallLifetimePlannerFactory
{
    public static ScalarCallLifetimePlanner Create(
        IControlFlowGraphBuilder graphs, IControlFlowNaturalLoopAnalyzer loops, ICallingInstructionClassifier calls)
    {
        var live = new LiveLocalTransfer();
        var origins = new LocalOriginTransfer();
        return new ScalarCallLifetimePlanner(
            new ScalarCandidateFinder(),
            new LoopedBodyFinder(graphs, loops),
            new CallLifetimeFlowSolver(live, origins),
            new CallLocalFinder(calls, live, origins));
    }
}
