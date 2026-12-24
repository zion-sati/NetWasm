// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.WasmToolsCache;

namespace NetWasm.Compiler.ComponentModel.Tests.WasmToolsCache;

public sealed class WasmToolsCacheTrimmerTests : CacheDirectoryTests
{
    private string[] Files() => Directory.GetFiles(CacheDirectory, "*", SearchOption.AllDirectories);

    // Four 100 byte entries, from the least to the most recently used.
    private string[] Entries()
    {
        var entries = new List<string>();
        for (var index = 0; index < 4; index++)
        {
            var path = Path.Combine(CacheDirectory, $"d{index}", $"entry{index}");
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, new byte[100]);
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddHours(index - 10));
            entries.Add(path);
        }
        return [.. entries];
    }

    [Fact]
    public void LeavesADirectoryWithinItsCapacityAlone()
    {
        Entries();

        new WasmToolsCacheTrimmer(CacheDirectory, 400).Trim();

        Assert.Equal(4, Files().Length);
    }

    [Fact]
    public void RemovesTheLeastRecentlyUsedEntriesUntilThreeQuartersOfTheCapacityRemain()
    {
        var entries = Entries();

        new WasmToolsCacheTrimmer(CacheDirectory, 350).Trim();

        Assert.False(File.Exists(entries[0]));
        Assert.False(File.Exists(entries[1]));
        Assert.True(File.Exists(entries[2]));
        Assert.True(File.Exists(entries[3]));
    }

    [Fact]
    public void TrimmingADirectoryThatIsNotThereLeavesItAlone() =>
        new WasmToolsCacheTrimmer(Path.Combine(Root, "gone"), 1).Trim();

    // An entry this build may not delete stays, and trimming goes on past it.
    [Fact]
    public void AnEntryItMayNotDeleteStaysAndTheTrimGoesOnPastIt()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }
        var entries = Entries();
        var directory = Path.GetDirectoryName(entries[0])!;
        File.SetUnixFileMode(directory, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        try
        {
            new WasmToolsCacheTrimmer(CacheDirectory, 350).Trim();

            Assert.True(File.Exists(entries[0]));
            Assert.False(File.Exists(entries[1]));
            Assert.False(File.Exists(entries[2]));
        }
        finally
        {
            File.SetUnixFileMode(directory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    [Fact]
    public void RejectsABlankDirectoryAndACapacityThatIsNotPositive()
    {
        Assert.Throws<ArgumentException>(() => new WasmToolsCacheTrimmer(" ", 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new WasmToolsCacheTrimmer(CacheDirectory, 0));
    }
}
