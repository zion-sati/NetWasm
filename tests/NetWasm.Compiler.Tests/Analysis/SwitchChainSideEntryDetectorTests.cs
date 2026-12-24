// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.SwitchChainShapes;

namespace NetWasm.Compiler.Tests.Analysis;

// A chain of cases is dup, ldc.i4, bne.un, pop, br each, then the final pop; the bne.un of a case targets the next case's
// dup, which is that chain's own edge. Control entering anywhere else past the first instruction is a side entry.
public sealed class SwitchChainSideEntryDetectorTests
{
    private const int Cases = 3;
    private const int Start = 1;

    // Offsets are twice the indices, so a detector that confuses them finds the wrong entry.
    private static readonly CilInstruction[] Instructions = [.. Chain(0, [100, 200, 100]).Select(
        (instruction, index) => instruction with { Offset = index * 2, NextOffset = index * 2 + 1 })];

    private readonly SwitchChainSideEntryDetector _detector = new();

    [Fact]
    public void ACaseChainNothingBranchesIntoHasNoSideEntry() =>
        Assert.False(_detector.HasSideEntry(new Dictionary<int, int>(), Instructions, Start, Cases));

    // The next case's start and the final pop are each entered once by the case before: the chain's own edges.
    [Fact]
    public void TheChainsOwnEdgesAreNotSideEntries()
    {
        var entries = new Dictionary<int, int> { [Instructions[6].Offset] = 1, [Instructions[11].Offset] = 1, [Instructions[16].Offset] = 1 };

        Assert.False(_detector.HasSideEntry(entries, Instructions, Start, Cases));
    }

    [Theory]
    [InlineData(6)]
    [InlineData(11)]
    [InlineData(16)]
    public void AnotherEntryAtACaseStartOrTheFinalPopIsASideEntry(int index) =>
        Assert.True(_detector.HasSideEntry(
            new Dictionary<int, int> { [Instructions[index].Offset] = 2 }, Instructions, Start, Cases));

    [Theory]
    [InlineData(2)]
    [InlineData(5)]
    [InlineData(9)]
    [InlineData(15)]
    public void AnEntryAnywhereElseInTheChainIsASideEntry(int index) =>
        Assert.True(_detector.HasSideEntry(
            new Dictionary<int, int> { [Instructions[index].Offset] = 1 }, Instructions, Start, Cases));

    // The chain's first instruction is where control is meant to enter, and offsets outside it are not its concern.
    [Fact]
    public void EntriesAtTheFirstInstructionOrOutsideTheChainAreNotSideEntries()
    {
        var entries = new Dictionary<int, int> { [Instructions[Start].Offset] = 5, [Instructions[0].Offset] = 5, [999] = 5 };

        Assert.False(_detector.HasSideEntry(entries, Instructions, Start, Cases));
    }
}
