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

    // Follows what unsigned tests say of the values they compare as well.
    public static IntegerRangeAnalysis CreateForUnsignedTests(IStackEffectResolver effects, IDeclaredValueRanges declared) =>
        Create(effects, declared, NoSlotSums.Instance, new UnsignedBranchNarrower(new BranchNarrower()));

    public static IntegerRangeAnalysis Create(IStackEffectResolver effects, IDeclaredValueRanges declared, ISlotSumReader sums) =>
        Create(effects, declared, sums, new BranchNarrower());

    private static IntegerRangeAnalysis Create(
        IStackEffectResolver effects, IDeclaredValueRanges declared, ISlotSumReader sums, IBranchNarrower narrower) => new(
        new RangeSlotPlanner(new UntrackedSlotFinder()),
        new BlockWalker(),
        new RangeBlockOrderer(new LoopHeaderFinder()),
        new RangeBlockRunner(
            new RangeInstructionStepper(effects, declared, new RangeCalculator(new BranchDecider(narrower)), new IdentityOperandReader(),
                new ComparisonTestReader(), sums),
            narrower),
        new RangeStateJoiner());
}
