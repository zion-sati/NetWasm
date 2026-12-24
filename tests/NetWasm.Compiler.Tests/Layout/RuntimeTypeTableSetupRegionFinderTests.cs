// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout;

namespace NetWasm.Compiler.Tests.Layout;

// A startup snapshot clears the regions, so CoreLib must read the same from a table whose regions are zero.
public sealed class RuntimeTypeTableSetupRegionFinderTests
{
    private const int Address = 4096;
    private const uint ClassFlag = 1 << 10;
    private const uint InterfaceFlag = 1 << 2;

    private static readonly RuntimeTypeTableSetupRegionFinder Finder = new();

    // Enough types for every section to span whole bytes.
    private static readonly ImmutableArray<RuntimeTypeTableEntry> Entries =
    [
        .. Enumerable.Range(1, 40).Select(id => new RuntimeTypeTableEntry(
            id, id > 30 ? InterfaceFlag : ClassFlag, 8 * id, id % 3 == 0 ? [8 * (id / 2)] : [], id is > 1 and <= 30 ? id / 2 : 0,
            id <= 30 ? [31 + id % 10, 31 + (id + 3) % 10] : [])
        {
            GenericArgumentTypeIds = id % 4 == 0 ? [1, id / 4] : [],
            RelatedTypeId = id % 5 == 0 ? id / 5 : 0,
            GenericDefinitionTypeId = id % 4 == 0 ? 2 : 0,
            AssemblyIndex = 1 + id / 9,
            TypeAttributes = id % 2,
            ImplementedInterfaceTypeIds = id <= 30 ? [31 + id % 10] : [],
        }),
    ];

    [Fact]
    public void AProgramThatAsksNoTypeAQuestionNeverReadsTheTableAgain()
    {
        Assert.Equal([new MemoryRegion(Address, 700)], Finder.Find(Address, [.. new byte[700]], readsFacts: false, readsInterfaces: false));
    }

    [Theory]
    [InlineData(false, false, false, false, false)]
    [InlineData(true, false, false, false, false)]
    [InlineData(false, true, false, false, false)]
    [InlineData(false, false, true, false, false)]
    [InlineData(false, true, false, true, false)]
    [InlineData(false, false, false, false, true)]
    [InlineData(true, true, true, true, false)]
    [InlineData(true, true, true, true, true)]
    public void CoreLibReadsTheSameWithoutTheRegions(bool generic, bool assemblies, bool related, bool names, bool interfaces)
    {
        var table = new RuntimeTypeTableEncoder().Encode(new(Entries, 8, generic, related, IncludeGenericDefinitions: true)
        {
            IncludeAssemblies = assemblies,
            IncludeTypeAttributes = true,
            IncludeInterfaces = interfaces,
            AssemblyTable = names ? [1, 2, 3, 4] : [],
        });

        var regions = Finder.Find(Address, table, readsFacts: true, interfaces);

        var cleared = table.ToArray();
        foreach (var region in regions)
        {
            cleared.AsSpan(region.Address - Address, region.Size).Clear();
        }
        var (before, after) = (new RuntimeTypeTableReader([.. table]), new RuntimeTypeTableReader(cleared));
        Assert.Equal(Entries.Select(entry => Facts(before, entry.TypeId)), Entries.Select(entry => Facts(after, entry.TypeId)));
        if (names)
        {
            Assert.Equal([1, 2, 3, 4], cleared[(int)after.Header(20)..]);
        }
        // Nothing of the sections only setup reads is left but the bits they share a byte with.
        AssertCleared(before.Header(5), before.Header(6));
        AssertCleared(before.Header(10), before.Header(interfaces ? 16 : 15) + (interfaces ? 0L : 1));
        Assert.Equal(0u, after.Header(10));

        void AssertCleared(long start, long end) =>
            Assert.All(cleared[(int)((start + 7) / 8)..(int)(end / 8)], static value => Assert.Equal(0, value));

        string Facts(RuntimeTypeTableReader reader, int id) => string.Join('|',
            reader.FlagWord(id), reader.GenericDefinition(id), reader.Attributes(id),
            generic ? string.Join(',', reader.GenericArguments(id) ?? []) : "",
            assemblies ? reader.Assembly(id) : 0,
            related ? reader.RelatedType(id) : 0,
            interfaces ? string.Join(',', reader.Interfaces(id)) : "");
    }

    [Fact]
    public void ASectionWithoutAWholeByteGivesNoRegion()
    {
        var table = new RuntimeTypeTableEncoder().Encode(new([new(1, ClassFlag, 8, [], 0, [])], 8, false, false, false));

        var regions = Finder.Find(0, table, readsFacts: true, readsInterfaces: false);

        Assert.All(regions, static region => Assert.True(region.Size > 0));
        Assert.DoesNotContain(regions, region => region.Address * 8L == new RuntimeTypeTableReader([.. table]).Header(5));
    }

    [Fact]
    public void RejectsAMissingTableAndANegativeAddress()
    {
        Assert.Throws<ArgumentException>(() => Finder.Find(0, default, false, false));
        Assert.Throws<ArgumentOutOfRangeException>(() => Finder.Find(-1, [], false, false));
    }
}
