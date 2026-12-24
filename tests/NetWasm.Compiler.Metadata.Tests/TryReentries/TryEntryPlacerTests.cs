// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.TryReentries;
using static NetWasm.Compiler.Metadata.Tests.TryReentries.TryReentryFixtures;

namespace NetWasm.Compiler.Metadata.Tests.TryReentries;

public sealed class TryEntryPlacerTests
{
    private readonly TryEntryPlacer _placer = new();

    [Fact]
    public void ADispatchAndAReenteringLeaveMoveTheInstructionsAfterThem()
    {
        var placement = _placer.Place(Reentering, ReenteringPlan(), Reentries());

        Assert.Equal(ReenteringPlacement().Starts, placement.Starts);
        Assert.Equal(ReenteringPlacement().Entries, placement.Entries);
        Assert.Equal(18, placement.Length);
    }

    [Fact]
    public void TriesEnteredOnlyByBranchesTakeOneInstructionEach()
    {
        ImmutableArray<CilInstruction> instructions = [.. Enumerable.Range(0, 10).Select(offset => At(offset, CilOperation.Nop))];

        var placement = _placer.Place(instructions, NestedPlan(), new Dictionary<int, TryReentry>());

        Assert.Equal(NestedPlacement().Starts, placement.Starts);
        Assert.Equal(NestedPlacement().Entries, placement.Entries);
        Assert.Equal(12, placement.Length);
    }
}
