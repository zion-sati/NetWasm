// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Cli.LoadedCompilers;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.Tests.LoadedCompilers;

public sealed class MemoryRoomCheckerTests : IMachineMemoryReader, ILastMemoryReader, ILastMemoryChecker, IEditProcessReader
{
    private const long Gigabyte = 1024L * 1024 * 1024;
    private static readonly string EditNote = Path.Combine("edits", "edit-process.json");
    private readonly Dictionary<string, long> _held = [];
    private MachineMemory _memory;
    private bool _isOld;
    private bool _editsRun;

    MachineMemory IMachineMemoryReader.Read() => _memory;

    LastMemory? ILastMemoryReader.Read(string notePath) => _held.TryGetValue(notePath, out var held) ? new(held, default) : null;

    bool ILastMemoryChecker.Check(LastMemory last) => !_isOld;

    RunningProcess? IEditProcessReader.Read(string folder)
    {
        Assert.Equal("edits", folder);
        return _editsRun ? new(7, default, "dotnet") : null;
    }

    private bool HasRoom(long total, long free, string? edits = null)
    {
        _memory = new(total, free);
        return new MemoryRoomChecker(this, this, this, this).Check("note", edits);
    }

    private bool Ends(long total, long free)
    {
        _memory = new(total, free);
        return new MemoryShortCondition(this).Holds();
    }

    // As machines with 8 GB, 8 GB of which graphics take some, and 64 GB say it.
    [Theory]
    [InlineData(8_584_425_472, 2 * Gigabyte, true)]
    [InlineData(7 * Gigabyte, 2 * Gigabyte, true)]
    [InlineData(7 * Gigabyte - 1, 7 * Gigabyte - 1, false)]
    [InlineData(8_584_425_472, 2 * Gigabyte - 1, false)]
    [InlineData(64 * Gigabyte, 7 * Gigabyte, false)]
    [InlineData(64 * Gigabyte, 8 * Gigabyte, true)]
    public void OneThatStartsHasRoomToStay(long total, long free, bool hasRoom)
    {
        Assert.Equal(hasRoom, HasRoom(total, free));
        if (hasRoom) Assert.False(Ends(total, free - Gigabyte));
    }

    // The first of a large program starts as that of any other.
    [Fact]
    public void OneThatEndedForWantOfMemoryIsNotStartedAgain()
    {
        const long total = 16 * Gigabyte, free = 3 * Gigabyte, held = 2 * Gigabyte;
        Assert.True(HasRoom(total, free));
        Assert.True(Ends(total, free - held));
        _held["note"] = held;

        // All that it held is free again.
        Assert.False(HasRoom(total, free));

        Assert.True(HasRoom(total, free + Gigabyte));
        Assert.False(Ends(total, free + Gigabyte - held));
    }

    [Theory]
    [InlineData(Gigabyte / 4, Gigabyte / 4)]
    // What no machine can have held is not known.
    [InlineData(16 * Gigabyte, 16 * Gigabyte)]
    [InlineData(16 * Gigabyte + 1, Gigabyte)]
    [InlineData(long.MaxValue, Gigabyte)]
    public void NeedsWhatTheLastOneHeld(long held, long needed)
    {
        const long total = 16 * Gigabyte;
        _held["note"] = held;
        var least = new MachineMemory(total, 0).LeastFree;

        Assert.True(HasRoom(total, least + needed));
        Assert.False(HasRoom(total, least + needed - 1));
    }

    [Theory]
    // The first build: both start, and nothing is known.
    [InlineData(false, false, Gigabyte + Gigabyte / 4)]
    [InlineData(false, true, 3 * Gigabyte)]
    // Its memory is no longer free.
    [InlineData(true, false, Gigabyte)]
    [InlineData(true, true, 2 * Gigabyte)]
    public void TheProcessOfTheEditsNeedsRoomTooUnlessItRuns(bool runs, bool isKnown, long needed)
    {
        const long total = 16 * Gigabyte;
        _editsRun = runs;
        if (isKnown) (_held["note"], _held[EditNote]) = (2 * Gigabyte, Gigabyte);
        var least = new MachineMemory(total, 0).LeastFree;

        Assert.True(HasRoom(total, least + needed, "edits"));
        Assert.False(HasRoom(total, least + needed - 1, "edits"));
    }

    [Theory]
    [InlineData(false, 6 * Gigabyte + 2 * Gigabyte)]
    [InlineData(true, Gigabyte + Gigabyte / 4)]
    public void AnOldNumberAsksForNoMoreThanAnOrdinaryProgram(bool isOld, long needed)
    {
        const long total = 16 * Gigabyte;
        (_held["note"], _held[EditNote], _isOld) = (6 * Gigabyte, 2 * Gigabyte, isOld);
        var least = new MachineMemory(total, 0).LeastFree;

        Assert.True(HasRoom(total, least + needed, "edits"));
        Assert.False(HasRoom(total, least + needed - 1, "edits"));
    }

    [Fact]
    public void AnOldNumberOfASmallProgramStillCounts()
    {
        const long total = 16 * Gigabyte;
        (_held["note"], _isOld) = (Gigabyte / 4, true);

        Assert.True(HasRoom(total, new MachineMemory(total, 0).LeastFree + Gigabyte / 4));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("memory", () => new MemoryRoomChecker(null!, this, this, this));
        Assert.Throws<ArgumentNullException>("last", () => new MemoryRoomChecker(this, null!, this, this));
        Assert.Throws<ArgumentNullException>("edits", () => new MemoryRoomChecker(this, this, null!, this));
        Assert.Throws<ArgumentNullException>("numbers", () => new MemoryRoomChecker(this, this, this, null!));
        Assert.Throws<ArgumentException>("notePath", () => new MemoryRoomChecker(this, this, this, this).Check("", null));
    }
}
