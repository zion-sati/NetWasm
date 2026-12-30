// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Security.Cryptography;
using NetWasm.Runtime.Pack.Materialization;
using NetWasm.Runtime.Pack.Planning;
using NetWasm.Runtime.Pack.Tests.TestSupport;

namespace NetWasm.Runtime.Pack.Tests.Materialization;

public sealed class SharedRuntimeMaterializationCacheTests
{
    private static readonly RuntimeMaterializationCacheKey Key = new(new string('a', 64));
    private static readonly RuntimeMaterializationCacheKey OtherKey = new(new string('b', 64));
    private static readonly RuntimeMaterializationCacheSlot Slot = new("wasm32", RuntimeWasmOptimization.Oz);
    private static readonly byte[] Module = [1, 2, 3];

    [Fact]
    public void AnotherProjectAndACleanBuildReuseTheLinkedRuntime()
    {
        using var directory = new TemporaryDirectory();
        var shared = directory.PathTo("shared");
        Writer(shared).Write(directory.PathTo("first"), Slot, Key, Module, Digest(Module));

        var other = Reader(shared).Read(directory.PathTo("second"), Slot, Key);
        Directory.Delete(directory.PathTo("first"), recursive: true);
        var cleaned = Reader(shared).Read(directory.PathTo("first"), Slot, Key);

        Assert.Equal(RuntimeMaterializationCacheOutcome.Hit, other.Outcome);
        Assert.Equal(Module, other.Bytes);
        Assert.Equal(RuntimeMaterializationCacheOutcome.Hit, cleaned.Outcome);
        Assert.Equal(Digest(Module), cleaned.Sha256);
    }

    [Fact]
    public void ARuntimeWithAnotherKeyIsNotReused()
    {
        using var directory = new TemporaryDirectory();
        var shared = directory.PathTo("shared");
        Writer(shared).Write(directory.PathTo("first"), Slot, Key, Module, Digest(Module));

        Assert.Equal(RuntimeMaterializationCacheOutcome.Miss,
            Reader(shared).Read(directory.PathTo("second"), Slot, OtherKey).Outcome);
        // A directory renamed to another key holds an entry that says which key it has.
        Directory.Move(Path.Combine(shared, Key.Value), Path.Combine(shared, OtherKey.Value));
        Assert.Equal(RuntimeMaterializationCacheOutcome.Miss,
            Reader(shared).Read(directory.PathTo("second"), Slot, OtherKey).Outcome);
    }

    [Fact]
    public void TheProjectsOwnEntryNeedsNoSharedCache()
    {
        using var directory = new TemporaryDirectory();
        var uses = new RecordingUses();
        // A file where the directory would be: nothing can be stored under it.
        var shared = directory.PathTo("shared");
        File.WriteAllText(shared, "occupied");
        Writer(shared).Write(directory.PathTo("own"), Slot, Key, Module, Digest(Module));

        var read = new SharedRuntimeMaterializationCacheReader(new RuntimeMaterializationCacheReader(), uses, shared)
            .Read(directory.PathTo("own"), Slot, Key);

        Assert.Equal(RuntimeMaterializationCacheOutcome.Hit, read.Outcome);
        Assert.Empty(uses.Entries);
    }

    [Fact]
    public void ADamagedSharedEntryIsLinkedAgain()
    {
        using var directory = new TemporaryDirectory();
        var shared = directory.PathTo("shared");
        Writer(shared).Write(directory.PathTo("own"), Slot, Key, Module, Digest(Module));
        var path = RuntimeMaterializationCachePaths.Entry(Path.Combine(shared, Key.Value), Slot);
        var bytes = File.ReadAllBytes(path);
        bytes[^40] ^= 1;
        File.WriteAllBytes(path, bytes);

        Assert.NotEqual(RuntimeMaterializationCacheOutcome.Hit,
            Reader(shared).Read(directory.PathTo("second"), Slot, Key).Outcome);
        Writer(shared).Write(directory.PathTo("second"), Slot, Key, Module, Digest(Module));
        Assert.Equal(RuntimeMaterializationCacheOutcome.Hit,
            Reader(shared).Read(directory.PathTo("third"), Slot, Key).Outcome);
    }

    // Builds that run at once write and read one entry: each sees all of it or none, and keeps its own copy.
    [Fact]
    public void BuildsAtOnceShareAnEntryWithoutReadingAnUnfinishedOne()
    {
        using var directory = new TemporaryDirectory();
        var shared = directory.PathTo("shared");
        var module = new byte[256 * 1024];
        new Random(1).NextBytes(module);
        var digest = Digest(module);

        Parallel.For(0, 8, new ParallelOptions { MaxDegreeOfParallelism = 4 }, build =>
        {
            for (var round = 0; round < 8; round++)
            {
                Writer(shared).Write(directory.PathTo($"writer{build}"), Slot, Key, module, digest);
                var read = Reader(shared).Read(directory.PathTo($"reader{build}"), Slot, Key);
                Assert.NotEqual(RuntimeMaterializationCacheOutcome.Corrupt, read.Outcome);
                if (read.Outcome == RuntimeMaterializationCacheOutcome.Hit)
                    Assert.Equal(module, read.Bytes);
                Assert.Equal(module, Reader(shared).Read(directory.PathTo($"writer{build}"), Slot, Key).Bytes);
            }
        });

        Assert.Equal(module, Reader(shared).Read(directory.PathTo("last"), Slot, Key).Bytes);
        Assert.Empty(Directory.EnumerateFiles(shared, "*.tmp", SearchOption.AllDirectories));
    }

    [Fact]
    public void ADamagedOwnEntryIsReplacedByTheSharedOne()
    {
        using var directory = new TemporaryDirectory();
        var shared = directory.PathTo("shared");
        Writer(shared).Write(directory.PathTo("own"), Slot, Key, Module, Digest(Module));
        File.WriteAllBytes(RuntimeMaterializationCachePaths.Entry(directory.PathTo("own"), Slot), [1]);

        Assert.Equal(Module, Reader(shared).Read(directory.PathTo("own"), Slot, Key).Bytes);
    }

    [Fact]
    public void ASharedHitMarksItsEntryUsed()
    {
        using var directory = new TemporaryDirectory();
        var shared = directory.PathTo("shared");
        var uses = new RecordingUses();
        Writer(shared).Write(directory.PathTo("own"), Slot, Key, Module, Digest(Module));

        new SharedRuntimeMaterializationCacheReader(new RuntimeMaterializationCacheReader(), uses, shared)
            .Read(directory.PathTo("second"), Slot, Key);

        Assert.Equal([Path.Combine(shared, Key.Value)], uses.Entries);
    }

    [Fact]
    public void MarkingMovesTheTimeAndToleratesARemovedEntry()
    {
        using var directory = new TemporaryDirectory();
        var entry = directory.PathTo("entry");
        Directory.CreateDirectory(entry);
        Directory.SetLastWriteTimeUtc(entry, new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        var marker = new RuntimeMaterializationCacheUseMarker();

        marker.Mark(entry);
        marker.Mark(directory.PathTo("absent"));

        Assert.True(Directory.GetLastWriteTimeUtc(entry).Year > 2020);
        Assert.False(Directory.Exists(directory.PathTo("absent")));
    }

    [Theory]
    [InlineData(400, "a b c d")]
    [InlineData(399, "c d")]
    [InlineData(100, "")]
    public void TrimsTheLeastRecentlyUsedEntriesPastItsCapacity(long capacity, string kept)
    {
        using var directory = new TemporaryDirectory();
        var shared = FourEntries(directory);

        new RuntimeMaterializationCacheTrimmer(capacity).Trim(shared);

        Assert.Equal(kept, Names(shared));
    }

    // The oldest entry is one another user wrote or a build has open: the next ones make the room.
    [Theory]
    [InlineData(typeof(IOException))]
    [InlineData(typeof(UnauthorizedAccessException))]
    public void AnEntryThatCannotBeRemovedDoesNotStopTheTrimming(Type failure)
    {
        using var directory = new TemporaryDirectory();
        var shared = FourEntries(directory);

        new RuntimeMaterializationCacheTrimmer(399, entry =>
        {
            if (entry.Name == "a") throw (Exception)Activator.CreateInstance(failure)!;
            entry.Delete(recursive: true);
        }).Trim(shared);

        Assert.Equal("a d", Names(shared));
    }

    [Fact]
    public void TrimmingToleratesAMissingDirectory()
    {
        using var directory = new TemporaryDirectory();

        new RuntimeMaterializationCacheTrimmer(1).Trim(directory.PathTo("absent"));

        Assert.False(Directory.Exists(directory.PathTo("absent")));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void AUserWithoutADataDirectoryHasNoSharedCache(string? root) =>
        Assert.Null(RuntimeMaterializationSharedCachePaths.DirectoryUnder(root));

    [Fact]
    public void MissingCapabilitiesAreRejected()
    {
        var reader = new RuntimeMaterializationCacheReader();
        var writer = new RuntimeMaterializationCacheWriter();
        Assert.Throws<ArgumentNullException>(() =>
            new SharedRuntimeMaterializationCacheReader(null!, new RecordingUses(), "shared"));
        Assert.Throws<ArgumentNullException>(() => new SharedRuntimeMaterializationCacheReader(reader, null!, "shared"));
        Assert.Throws<ArgumentException>(() =>
            new SharedRuntimeMaterializationCacheReader(reader, new RecordingUses(), " "));
        Assert.Throws<ArgumentNullException>(() =>
            new SharedRuntimeMaterializationCacheWriter(null!, new RuntimeMaterializationCacheTrimmer(1), "shared"));
        Assert.Throws<ArgumentNullException>(() => new SharedRuntimeMaterializationCacheWriter(writer, null!, "shared"));
        Assert.Throws<ArgumentException>(() =>
            new SharedRuntimeMaterializationCacheWriter(writer, new RuntimeMaterializationCacheTrimmer(1), ""));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RuntimeMaterializationCacheTrimmer(0));
    }

    private static string FourEntries(TemporaryDirectory directory)
    {
        var shared = directory.PathTo("shared");
        foreach (var (name, day) in new[] { ("d", 4), ("b", 2), ("a", 1), ("c", 3) })
        {
            var file = Path.Combine(shared, name, "wasm32", "Oz.nwcache");
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllBytes(file, new byte[100]);
            Directory.SetLastWriteTimeUtc(
                Path.Combine(shared, name), new DateTime(2026, 1, day, 0, 0, 0, DateTimeKind.Utc));
        }
        return shared;
    }

    private static string Names(string shared) =>
        string.Join(' ', Directory.GetDirectories(shared).Select(Path.GetFileName).Order());

    private static SharedRuntimeMaterializationCacheReader Reader(string shared) =>
        new(new RuntimeMaterializationCacheReader(), new RuntimeMaterializationCacheUseMarker(), shared);

    private static SharedRuntimeMaterializationCacheWriter Writer(string shared) =>
        new(new RuntimeMaterializationCacheWriter(), new RuntimeMaterializationCacheTrimmer(1024 * 1024), shared);

    private static string Digest(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    private sealed class RecordingUses : IRuntimeMaterializationCacheUseMarker
    {
        public List<string> Entries { get; } = [];

        public void Mark(string entryDirectory) => Entries.Add(entryDirectory);
    }
}
