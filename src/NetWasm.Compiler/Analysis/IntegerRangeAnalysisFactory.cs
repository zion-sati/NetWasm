// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Ranges;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal static class IntegerRangeAnalysisFactory
{
    public static IntegerRangeAnalysis Create(IStackEffectResolver effects, IDeclaredValueRanges declared) =>
        Create(effects, declared, NoSlotSums.Instance);

    public static IntegerRangeAnalysis Create(IStackEffectResolver effects, IDeclaredValueRanges declared, ISlotSumReader sums) => new(
        new RangeSlotPlanner(new UntrackedSlotFinder()),
        new BlockWalker(),
        new RangeBlockOrderer(new LoopHeaderFinder()),
        new RangeBlockRunner(
            new RangeInstructionStepper(effects, declared, new RangeCalculator(new BranchDecider(new BranchNarrower())), new IdentityOperandReader(),
                new ComparisonTestReader(), sums),
            new BranchNarrower()),
        new RangeStateJoiner());
}
