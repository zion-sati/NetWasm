// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Tests.Units;

public sealed class CompiledUnitStoreTests
{
    private static CompiledUnit Unit(string identity, UnitAnswer stringAnswer) =>
        new(identity,
            new(1, 2),
            [new(UnitQueryKind.StringLayout, "hello", stringAnswer), new(UnitQueryKind.StringTypeId, "", GivenAnswer.Of(5, 6))],
            [0x00, 0x10, 0xAC, 0x02, 0x0B],
            [new(2, 2, WasmIndexSpace.Function, "method:Program::Helper", false)],
            3)
        {
            FunctionName = identity.Replace("::", "_", StringComparison.Ordinal),
            Parameters = [NetWasm.Compiler.Core.CliValueKind.I4],
            Result = NetWasm.Compiler.Core.CliValueKind.I8,
            IsNoInlining = true,
            EnvironmentKey = "env",
            BlockEmissionCounts = ImmutableDictionary<int, int>.Empty.Add(0, 1).Add(4, 2),
        };

    private static UnitStoreChange Change(UnitSegmentWriter writer, int sequence = 1)
    {
        var entries = writer.Entries.Select(entry => new UnitManifestEntry(entry.Hash, 0, entry.Offset)).ToArray();
        return new([UnitStoreSegment.Of(sequence, writer)],
            UnitManifestFormat.Write([UnitActorFixture.Listed(sequence, writer)], entries, sequence + 1),
            new HashSet<int> { sequence }, "summary");
    }

    // A segment that fills while the compile runs is sealed before the commit: written where the store keeps its
    // segments under its sequence (a file beside the store, or a browser session's array), unlisted until a manifest
    // names it.
    [Fact]
    public void ASegmentSealedBeforeTheCommitIsWrittenWhereTheStoreKeepsItsSegments()
    {
        var writer = new UnitSegmentWriter();
        Assert.True(writer.Add(Unit("Program::Run", GivenAnswer.Of(3, 4))));
        var expected = UnitStoreMemory.Bytes(writer);

        var memory = new UnitStoreMemory();
        new MemoryUnitSegmentSealer(memory).Seal("app", 7, writer);
        Assert.Equal(expected, memory.Segment("app", 7));
        Assert.Null(memory.Manifest("app"));

        var location = Path.Combine(Path.GetTempPath(), "netwasm-sealed-" + Guid.NewGuid().ToString("N"));
        try
        {
            new FileUnitSegmentSealer(new UnitFileWriter()).Seal(location, 7, writer);
            Assert.Equal(expected, File.ReadAllBytes(UnitStoreFiles.Segment(UnitStoreFiles.Directory(location), 7)));
        }
        finally
        {
            if (Directory.Exists(UnitStoreFiles.Directory(location))) Directory.Delete(UnitStoreFiles.Directory(location), recursive: true);
        }
    }

    [Fact]
    public void AUnitIsReadInPlaceAsItWasWritten()
    {
        var unit = Unit("Program::Run", GivenAnswer.Of(3, 4));
        var writer = new UnitSegmentWriter();
        Assert.True(writer.Add(unit));
        var memory = new UnitStoreMemory();
        new MemoryUnitStoreCommitter(memory).Commit("app", Change(writer));

        using var store = new MemoryUnitStoreLoader(memory).Load("app");

        var location = Assert.IsType<UnitLocation>(store.Find("Program::Run"));
        var segment = store.Segments[location.Segment]!;
        var restored = UnitActorFixture.Read(segment, segment.Record(location.Offset));
        Assert.Equal(unit.Identity, restored.Identity);
        Assert.Equal(unit.Input, restored.Input);
        Assert.Equal(unit.Dependencies, restored.Dependencies);
        Assert.Equal(unit.Body, restored.Body);
        Assert.Equal(unit.Relocations, restored.Relocations);
        Assert.Equal(unit.InstructionCount, restored.InstructionCount);
        Assert.Equal(unit.FunctionName, restored.FunctionName);
        Assert.Equal(unit.Parameters, restored.Parameters);
        Assert.Equal(unit.Result, restored.Result);
        Assert.Equal(unit.IsNoInlining, restored.IsNoInlining);
        Assert.Equal(unit.EnvironmentKey, restored.EnvironmentKey);
        Assert.Equal(unit.BlockEmissionCounts, restored.BlockEmissionCounts);
        Assert.Empty(restored.CallSites);
        Assert.Null(store.Find("Program::Other"));
    }

    // A unit's call sites read back as written, past its root map's queries.
    [Fact]
    public void AUnitsCallSitesReadBackPastItsRootMap()
    {
        var unit = Unit("Program::Run", GivenAnswer.Of(3, 4)) with
        {
            RootMap = [1, 2, 3, 4],
            RootMapDependencies = [new(UnitQueryKind.StringTypeId, "rooted", GivenAnswer.Of(7, 8))],
            CallSites = [5, 0, long.MinValue | 9],
        };
        var writer = new UnitSegmentWriter();
        Assert.True(writer.Add(unit));
        var memory = new UnitStoreMemory();
        new MemoryUnitStoreCommitter(memory).Commit("app", Change(writer));

        using var store = new MemoryUnitStoreLoader(memory).Load("app");

        var location = Assert.IsType<UnitLocation>(store.Find("Program::Run"));
        var record = store.Segments[location.Segment]!.Record(location.Offset);
        Assert.Equal(3, record.CallSiteCount);
        Assert.Equal(unit.CallSites, record.CallSites());
        Assert.Equal(unit.CallSites, UnitActorFixture.Read(store.Segments[0]!, record).CallSites);
        Assert.Equal(unit.RootMapDependencies, UnitActorFixture.Read(store.Segments[0]!, record).RootMapDependencies);
        Assert.Equal(unit.Body, UnitActorFixture.Read(store.Segments[0]!, record).Body);
    }

    // A function returning several values keeps the results after its first with its parameters.
    [Fact]
    public void AUnitsFurtherResultsReadBack()
    {
        var unit = Unit("Program::Pair", GivenAnswer.Of(3, 4)) with
        {
            MoreResults = [NetWasm.Compiler.Core.CliValueKind.F8, NetWasm.Compiler.Core.CliValueKind.I4],
        };
        var writer = new UnitSegmentWriter();
        Assert.True(writer.Add(unit));
        var memory = new UnitStoreMemory();
        new MemoryUnitStoreCommitter(memory).Commit("app", Change(writer));

        using var store = new MemoryUnitStoreLoader(memory).Load("app");

        var location = Assert.IsType<UnitLocation>(store.Find("Program::Pair"));
        var record = store.Segments[location.Segment]!.Record(location.Offset);
        Assert.Equal(unit.MoreResults, UnitActorFixture.Read(store.Segments[0]!, record).MoreResults);
        Assert.Equal(unit.Parameters, UnitActorFixture.Read(store.Segments[0]!, record).Parameters);
        Assert.Equal(unit.Relocations, UnitActorFixture.Read(store.Segments[0]!, record).Relocations);
        Assert.Equal(unit.BlockEmissionCounts, UnitActorFixture.Read(store.Segments[0]!, record).BlockEmissionCounts);
    }

    // A unit a segment cannot hold is declined as full, so another segment can take it; one it
    // already holds or whose answer disagrees is refused (issue 229).
    [Fact]
    public void ASegmentDeclinesAUnitAsFullOnlyWhenItDoesNotFit()
    {
        Assert.False(new UnitSegmentWriter(sectionLimit: 1).Add(Unit("Program::A", GivenAnswer.Of(3, 4)), out var full));
        Assert.True(full);
        var writer = new UnitSegmentWriter();
        Assert.True(writer.Add(Unit("Program::A", GivenAnswer.Of(3, 4)), out full));
        Assert.False(full);
        Assert.False(writer.Add(Unit("Program::A", GivenAnswer.Of(3, 4)), out full));
        Assert.False(full);
        Assert.False(writer.Add(Unit("Program::B", GivenAnswer.Of(9, 9)), out full));
        Assert.False(full);
    }

    [Fact]
    public void ASegmentStoresEachQueryOnceAndRefusesADisagreeingAnswer()
    {
        var writer = new UnitSegmentWriter();
        Assert.True(writer.Add(Unit("Program::A", GivenAnswer.Of(3, 4))));
        Assert.True(writer.Add(Unit("Program::B", GivenAnswer.Of(3, 4))));
        Assert.False(writer.Add(Unit("Program::C", GivenAnswer.Of(9, 9))));
        Assert.False(writer.Add(Unit("Program::A", GivenAnswer.Of(3, 4))));
        var memory = new UnitStoreMemory();
        new MemoryUnitStoreCommitter(memory).Commit("app", Change(writer));

        using var store = new MemoryUnitStoreLoader(memory).Load("app");

        var segment = store.Segments[0]!;
        Assert.Equal(2, segment.QueryCount);
        Assert.Equal(2, store.Count);
        Assert.Null(store.Find("Program::C"));
    }

    [Fact]
    public void AManifestOfAnotherVersionReadsAsNoUnits()
    {
        var writer = new UnitSegmentWriter();
        writer.Add(Unit("Program::Run", GivenAnswer.Of(3, 4)));
        var change = Change(writer);
        change.Manifest![4] = 4;
        var memory = new UnitStoreMemory();
        new MemoryUnitStoreCommitter(memory).Commit("app", change);

        using var store = new MemoryUnitStoreLoader(memory).Load("app");

        Assert.Equal(0, store.Count);
        Assert.Null(store.Find("Program::Run"));
    }

    [Fact]
    public void MappedFilesReadTheCommittedUnitsAndDeadSegmentsAreDeleted()
    {
        var location = Path.Combine(Path.GetTempPath(), "netwasm-units-" + Guid.NewGuid().ToString("N"));
        try
        {
            var first = new UnitSegmentWriter();
            first.Add(Unit("Program::Run", GivenAnswer.Of(3, 4)));
            new FileUnitStoreCommitter(new UnitFileDeleter(), new UnitFileWriter(), new AbandonedUnitFileFinder()).Commit(location, Change(first, 1));
            var second = new UnitSegmentWriter();
            second.Add(Unit("Program::Next", GivenAnswer.Of(3, 4)));
            new FileUnitStoreCommitter(new UnitFileDeleter(), new UnitFileWriter(), new AbandonedUnitFileFinder()).Commit(location, Change(second, 2));

            using (var store = new MappedFileUnitStoreLoader(new NoUnitMemoryPrefetcher()).Load(location))
            {
                var found = Assert.IsType<UnitLocation>(store.Find("Program::Next"));
                Assert.Equal("Program_Next", store.Segments[found.Segment]!.Record(found.Offset).FunctionName.ToString());
                Assert.Null(store.Find("Program::Run"));
            }
            var directory = UnitStoreFiles.Directory(location);
            Assert.False(File.Exists(UnitStoreFiles.Segment(directory, 1)));
            Assert.True(File.Exists(UnitStoreFiles.Segment(directory, 2)));
            Assert.Equal("summary", File.ReadAllText(Path.Combine(directory, "last-compile.txt")));
        }
        finally
        {
            if (Directory.Exists(location)) Directory.Delete(location, recursive: true);
        }
    }

    [Fact]
    public void ATruncatedSegmentLeavesItsUnitsUnfound()
    {
        var writer = new UnitSegmentWriter();
        writer.Add(Unit("Program::Run", GivenAnswer.Of(3, 4)));
        var change = Change(writer);
        var memory = new UnitStoreMemory();
        new MemoryUnitStoreCommitter(memory).Commit("app", change);
        var segment = memory.Segment("app", 1)!;
        var truncated = GC.AllocateUninitializedArray<byte>(segment.Length - 8, pinned: true);
        segment.AsSpan(0, truncated.Length).CopyTo(truncated);

        using var store = UnitStoreReader.Read(change.Manifest!, _ => new PinnedUnitSegmentMemory(truncated));

        Assert.Null(store.Find("Program::Run"));
    }
}
