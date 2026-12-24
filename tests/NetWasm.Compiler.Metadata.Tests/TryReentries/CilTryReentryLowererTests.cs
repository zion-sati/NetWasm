// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.TryReentries;
using static NetWasm.Compiler.Metadata.Tests.TryReentries.TryReentryFixtures;

namespace NetWasm.Compiler.Metadata.Tests.TryReentries;

public sealed class CilTryReentryLowererTests
{
    private readonly Actors _actors = new();

    private LoweredTryReentryBody Lower(ImmutableArray<CilExceptionRegion> regions) =>
        new CilTryReentryLowerer(_actors, _actors, _actors, _actors, _actors, _actors).Lower(Reentering, regions, 3);

    [Fact]
    public void ABodyWithoutRegionsIsUnchangedAndUnread()
    {
        var lowered = Lower([]);

        Assert.Equal(new(Reentering, [], [], 0), lowered);
        Assert.Empty(_actors.Calls);
    }

    [Fact]
    public void ABodyThatEntersNoTryIsUnchanged()
    {
        _actors.Entered = new HashSet<ExceptionZone>();

        Assert.Equal(new(Reentering, ReenteringRegions, [], 0), Lower(ReenteringRegions));
        Assert.Equal(["reentries", "entered"], _actors.Calls);
    }

    [Fact]
    public void AReenteredTryAddsAnIntegerLocalAndTwoStackSlots()
    {
        var lowered = Lower(ReenteringRegions);

        Assert.Equal(_actors.Instructions, lowered.Instructions);
        Assert.Equal(_actors.Regions, lowered.ExceptionRegions);
        Assert.Equal([CliTypeIdentity.FromStackKind(CliValueKind.I4)], lowered.AddedLocals);
        Assert.Equal(2, lowered.AdditionalMaxStack);
        Assert.Equal(["reentries", "entered", "plan 3", "place", "write", "remap"], _actors.Calls);
    }

    [Fact]
    public void TriesEnteredOnlyByBranchesAddNeither()
    {
        _actors.Entries = NestedPlan();

        var lowered = Lower(ReenteringRegions);

        Assert.Equal(_actors.Instructions, lowered.Instructions);
        Assert.Empty(lowered.AddedLocals);
        Assert.Equal(0, lowered.AdditionalMaxStack);
    }

    private sealed class Actors : ITryReentryFinder, IEnteredTryFinder, ITryEntryPlanner, ITryEntryPlacer,
        IReenteredInstructionWriter, IReenteredRegionRemapper
    {
        private readonly IReadOnlyDictionary<int, TryReentry> _reentries = Reentries();
        private readonly TryEntryPlacement _placement = ReenteringPlacement();

        public IReadOnlySet<ExceptionZone> Entered { get; set; } = new HashSet<ExceptionZone> { Reentered };

        public TryEntryPlan Entries { get; set; } = ReenteringPlan();

        public ImmutableArray<CilInstruction> Instructions { get; } = [At(0, CilOperation.Return)];

        public ImmutableArray<CilExceptionRegion> Regions { get; } = [Catch(9, 1, 10, 1)];

        public List<string> Calls { get; } = [];

        public IReadOnlyDictionary<int, TryReentry> Find(ImmutableArray<CilInstruction> instructions, ImmutableArray<CilExceptionRegion> regions)
        {
            Calls.Add("reentries");
            return _reentries;
        }

        public IReadOnlySet<ExceptionZone> Find(ImmutableArray<CilInstruction> instructions, ImmutableArray<CilExceptionRegion> regions,
            IReadOnlyDictionary<int, TryReentry> reentries)
        {
            Calls.Add("entered");
            Assert.Same(_reentries, reentries);
            return Entered;
        }

        public TryEntryPlan Plan(IReadOnlySet<ExceptionZone> entered, IReadOnlyDictionary<int, TryReentry> reentries, int localCount)
        {
            Calls.Add($"plan {localCount}");
            Assert.Same(Entered, entered);
            Assert.Same(_reentries, reentries);
            return Entries;
        }

        public TryEntryPlacement Place(ImmutableArray<CilInstruction> instructions, TryEntryPlan plan, IReadOnlyDictionary<int, TryReentry> reentries)
        {
            Calls.Add("place");
            Assert.Same(Entries, plan);
            Assert.Same(_reentries, reentries);
            return _placement;
        }

        public ImmutableArray<CilInstruction> Write(ImmutableArray<CilInstruction> instructions,
            IReadOnlyDictionary<int, TryReentry> reentries, TryEntryPlan plan, TryEntryPlacement placement)
        {
            Calls.Add("write");
            Assert.Same(_reentries, reentries);
            Assert.Same(Entries, plan);
            Assert.Same(_placement, placement);
            return Instructions;
        }

        public ImmutableArray<CilExceptionRegion> Remap(ImmutableArray<CilExceptionRegion> regions, TryEntryPlan plan, TryEntryPlacement placement)
        {
            Calls.Add("remap");
            Assert.Same(Entries, plan);
            Assert.Same(_placement, placement);
            return Regions;
        }
    }
}
