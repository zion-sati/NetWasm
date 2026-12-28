// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.LocalValues;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.LocalValues;

using static LocalValueFixtures;

public sealed class DerivedLocalFinderTests
{
    private static readonly HeldValue Unknown = new(9, 0);

    private static LocalLoad Load(int offset, int block, params (int Source, int Added)[] others) =>
        new(offset, block, Unknown, [.. others.Select(static other => new DerivedLoad(other.Source, other.Added))]);

    // The answer for ints 0 to 3, of which each has as many loads in the body as given here, and one more where named.
    private static IReadOnlyDictionary<int, DerivedLoad> Find(
        Dictionary<int, LocalLoad[]> loads, Dictionary<(int, int), int>? stores = null, int? unreached = null, FixedLoads? reader = null)
    {
        var uses = loads.ToDictionary(static pair => pair.Key, pair => new LocalUses(
            [.. pair.Value.Select(static load => load.Offset), .. pair.Key == unreached ? (int[])[99] : []], [], []));
        reader ??= new(new(loads.ToDictionary(static pair => pair.Key, static pair => pair.Value.ToList()), stores ?? []));
        return new DerivedLocalFinder(reader, new FixedUses(uses)).Find(Methods.Read(Ints(new IntegerCode().Ld(0).Op(CilOperation.Return))));
    }

    [Fact]
    public void AConstantNeedsNoOtherLocal()
    {
        var found = Find(new() { [0] = [new(4, 0, new(HeldValue.Constant, 7), [new(1, 0)])] });

        Assert.Equal(new DerivedLoad(null, 7), Assert.Single(found).Value);
        Assert.Equal([4], found.Keys);
    }

    [Fact]
    public void TheLocalThatNeedsNoAdditionComesFirstAndThenTheFirst()
    {
        var found = Find(new() { [0] = [Load(4, 0, (3, 0), (2, 0), (1, 5))] });

        Assert.Equal(new DerivedLoad(2, 0), found[4]);
    }

    [Theory]
    [InlineData(0, 1, false)]
    [InlineData(1, 1, true)]
    [InlineData(1, 2, false)]
    [InlineData(2, 2, true)]
    public void AStoreInTheBlockPaysForAnAddition(int stores, int additions, bool found)
    {
        var loads = Enumerable.Range(0, additions).Select(static offset => Load(offset, 1, (1, 3))).ToArray();

        Assert.Equal(found ? additions : 0, Find(new() { [0] = loads }, new() { [(1, 0)] = stores, [(0, 0)] = 5 }).Count);
    }

    [Fact]
    public void EachLoadHasToBeGiven() => Assert.Empty(Find(new() { [0] = [Load(1, 0, (1, 0)), Load(2, 0)] }));

    [Fact]
    public void ALoadControlNeverReachesKeepsTheLocal() => Assert.Empty(Find(new() { [0] = [Load(1, 0, (1, 0))] }, unreached: 0));

    // The one with fewer loads is read as the other, which stays; the third is then read as that too, not as the first.
    [Fact]
    public void ALocalReadInPlaceOfAnotherStays()
    {
        var found = Find(new()
        {
            [0] = [Load(1, 0, (1, 0), (2, 0)), Load(2, 0, (1, 0), (2, 0)), Load(3, 0, (1, 0), (2, 0))],
            [1] = [Load(4, 0, (0, 0), (2, 0))],
            [2] = [Load(5, 0, (0, 0), (1, 0)), Load(6, 0, (0, 0), (1, 0))],
        });

        Assert.Equal([4, 5, 6], found.Keys.Order());
        Assert.All(found.Values, static load => Assert.Equal(new(0, 0), load));
    }

    // Its own stores stay, so reading it as a third would leave nothing out.
    [Fact]
    public void ALocalThatIsReadForAnotherKeepsItsOwnLoads()
    {
        var found = Find(new() { [0] = [Load(1, 0, (1, 0))], [1] = [Load(2, 0, (2, 0)), Load(3, 0, (2, 0))] });

        Assert.Equal(new(1, 0), Assert.Single(found).Value);
    }

    [Fact]
    public void AsksOnlyForIntsThatAreLoaded()
    {
        var reader = new FixedLoads(new(new Dictionary<int, List<LocalLoad>>(), new Dictionary<(int, int), int>()));

        Assert.Empty(Find(new() { [1] = [Load(1, 0)], [2] = [], [7] = [Load(2, 0)] }, reader: reader));

        Assert.Equal([1], reader.Asked!);
    }

    [Fact]
    public void RejectsAMissingMethod() => Assert.Throws<ArgumentNullException>("method", () =>
        new DerivedLocalFinder(new LocalLoadReader(Flow, Runner), new LocalUseReader()).Find(null!));

    private sealed class FixedLoads(LocalLoads loads) : ILocalLoadReader
    {
        public IReadOnlySet<int>? Asked { get; private set; }

        public LocalLoads Read(LocalMethod method, IReadOnlySet<int> locals)
        {
            Asked = locals;
            return loads;
        }
    }

    private sealed class FixedUses(IReadOnlyDictionary<int, LocalUses> uses) : ILocalUseReader
    {
        public IReadOnlyDictionary<int, LocalUses> Read(CilMethodBody body) => uses;
    }
}
