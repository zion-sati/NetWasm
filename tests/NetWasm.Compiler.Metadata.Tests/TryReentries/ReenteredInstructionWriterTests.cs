// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.TryReentries;
using static NetWasm.Compiler.Metadata.Tests.TryReentries.TryReentryFixtures;

namespace NetWasm.Compiler.Metadata.Tests.TryReentries;

public sealed class ReenteredInstructionWriterTests
{
    // Entry points before the instruction their tries start at, a re-entering leave in its place, the rest copied; what
    // is added stands for the instruction it comes with.
    [Fact]
    public void EachInstructionIsWrittenAfterTheEntryPointsOfTheTriesStartingAtIt()
    {
        var builders = new Builders();
        var instructions = Reentering.SetItem(5, Reentering[5] with { OriginalOffset = 50 });
        var plan = ReenteringPlan() with { TriesAt = new Dictionary<int, ExceptionZone[]> { [1] = [Outer, Reentered] } };
        var placement = ReenteringPlacement() with { Length = 11 };

        var written = new ReenteredInstructionWriter(builders, builders, builders).Write(instructions, Reentries(), plan, placement);

        Assert.Equal(Enumerable.Range(0, 11), written.Select(instruction => instruction.Offset));
        Assert.Equal(Enumerable.Range(1, 11), written.Select(instruction => instruction.NextOffset));
        Assert.Equal([1000, 7, 4, 1001, 1002, 1003, 1004, 2, 2, 1006, 1007],
            written.Select(instruction => Assert.IsType<CilOperand.ConstantI4>(instruction.Operand).Value));
        Assert.Equal([0, 1, 1, 1, 2, 3, 4, 50, 50, 6, 7], written.Select(instruction => instruction.SourceOffset));
        Assert.Equal([1, 0, 0, 1, 1, 1, 1, 0, 0, 1, 1], written.Select(instruction => instruction.CallSite));
        Assert.All(written, instruction => Assert.Equal(CilOperation.LoadInt32, instruction.Operation));
    }

    private sealed class Builders : ITryEntryPointBuilder, IReentryLeaveBuilder, ICopiedInstructionRetargeter
    {
        public ImmutableArray<LoweredInstruction> Build(ExceptionZone zone, TryEntryPlan plan, TryEntryPlacement placement) => [Marked(zone.End)];

        public ImmutableArray<LoweredInstruction> Build(TryReentry reentry, TryEntryPlan plan, TryEntryPlacement placement) =>
            [Marked(reentry.Target), Marked(reentry.Target)];

        public LoweredInstruction Retarget(CilInstruction instruction, TryEntryPlan plan, TryEntryPlacement placement) =>
            Marked(1000 + instruction.Offset) with { CallSite = 1 };

        private static LoweredInstruction Marked(int value) => new(CilOperation.LoadInt32, new CilOperand.ConstantI4(value));
    }
}
