// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.TryReentries;
using static NetWasm.Compiler.Metadata.Tests.TryReentries.TryReentryFixtures;

namespace NetWasm.Compiler.Metadata.Tests.TryReentries;

public sealed class TryReentryFinderTests
{
    private readonly FakeNestings _nestings = new();
    private readonly FakeEntered _entered = new();

    private IReadOnlyDictionary<int, TryReentry> Find(ImmutableArray<CilInstruction> instructions, params CilExceptionRegion[] regions) =>
        new TryReentryFinder(_nestings, _entered).Find(instructions, [.. regions]);

    [Theory]
    [InlineData(CilExceptionRegionKind.Catch, true)]
    [InlineData(CilExceptionRegionKind.Filter, true)]
    [InlineData(CilExceptionRegionKind.Finally, false)]
    [InlineData(CilExceptionRegionKind.Fault, false)]
    public void ALeaveFromACatchOrFilterHandlerIntoItsTryReentersIt(CilExceptionRegionKind kind, bool reenters)
    {
        _entered.Zones[(5, 2)] = [Reentered];

        var reentries = Find(Reentering, Region(kind, 1, 3, 4, 2));

        Assert.Equal(reenters ? Reentries() : new Dictionary<int, TryReentry>(), reentries);
        Assert.Equal([(3, 7), (5, 2)], _entered.Asked);
        Assert.All(_entered.Nestings, nesting => Assert.Same(_nestings.Result, nesting));
    }

    [Fact]
    public void ABranchOrAnUntargetedLeaveIsNoReentry()
    {
        Assert.Empty(Find([At(0, CilOperation.Branch, 0), At(1, CilOperation.Leave)], Catch(0, 1, 1, 1)));
        Assert.Empty(_entered.Asked);
    }

    // The leave is in the second region's handler, not in the first's.
    [Fact]
    public void ALeaveReentersTheTryOfTheHandlerItIsIn()
    {
        _entered.Zones[(5, 2)] = [Reentered];

        Assert.Equal(Reentries(), Find(Reentering, Catch(1, 3, 6, 1), Catch(1, 3, 4, 2)));
        Assert.Empty(Find(Reentering, Catch(1, 3, 6, 1)));
    }

    // Two tries entered, each with a catch around the leave: the first region's, whatever order the zones are in.
    [Fact]
    public void TheFirstRegionOfTheEnteredTriesDecides()
    {
        _entered.Zones[(5, 2)] = [Try(2, 4), Try(2, 3)];

        Assert.Equal(new TryReentry(Try(2, 4), 2),
            Assert.Single(Find(Reentering, Catch(2, 1, 4, 1), Catch(2, 2, 4, 2), Catch(2, 1, 4, 2))).Value);
    }

    public static TheoryData<int, int, int, bool> OtherZones() => new()
    {
        { (int)ExceptionZoneKind.Try, 2, 3, true },
        { (int)ExceptionZoneKind.Try, 1, 3, false },
        { (int)ExceptionZoneKind.Try, 2, 9, false },
        { (int)ExceptionZoneKind.Handler, 2, 3, false },
    };

    [Theory]
    [MemberData(nameof(OtherZones))]
    public void BesidesItsTryALeaveMayEnterOnlyTriesInItThatStartAtTheTarget(int kind, int start, int end, bool reenters)
    {
        _entered.Zones[(5, 2)] = [new(start, end, (ExceptionZoneKind)kind), Reentered];

        Assert.Equal(reenters ? 1 : 0, Find(Reentering, Catch(1, 3, 4, 2)).Count);
    }

    private sealed class FakeNestings : IExceptionZoneNestingBuilder
    {
        public ExceptionZoneNesting Result { get; } = new([], [], new Dictionary<int, int>());

        public ExceptionZoneNesting? Build(ImmutableArray<CilInstruction> instructions, ImmutableArray<CilExceptionRegion> regions) => Result;
    }

    private sealed class FakeEntered : IEnteredZoneFinder
    {
        public Dictionary<(int Offset, int Target), ExceptionZone[]> Zones { get; } = [];

        public List<(int Offset, int Target)> Asked { get; } = [];

        public List<ExceptionZoneNesting?> Nestings { get; } = [];

        public IReadOnlyList<ExceptionZone> Find(ImmutableArray<CilExceptionRegion> regions, ExceptionZoneNesting? nesting, int offset, int target)
        {
            Asked.Add((offset, target));
            Nestings.Add(nesting);
            return Zones.GetValueOrDefault((offset, target), []);
        }
    }
}
