// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Tests.LoadedCompilers;

public sealed class LastMemoryTests : TimeProvider, IDisposable
{
    private readonly DateTimeOffset _now = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
    private readonly string _folder = Directory.CreateTempSubdirectory("nwc-memory-").FullName;

    public override DateTimeOffset GetUtcNow() => _now;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private string Note => Path.Combine(_folder, "loaded-compiler.json");

    private string Number => Path.Combine(_folder, "loaded-compiler.memory");

    [Fact]
    public void TheNextProcessReadsWhatTheLastOneHeld()
    {
        var held = 1_950_000_000L;
        var writer = new LastMemoryWriter(() => held);
        // One that was killed while it wrote.
        File.WriteAllText(Number + ".new", "12");
        Assert.Null(new LastMemoryReader().Read(Note));

        writer.Write(Note);
        Assert.Equal(held, new LastMemoryReader().Read(Note)?.Held);
        held = 7;
        writer.Write(Note);

        Assert.Equal(7, new LastMemoryReader().Read(Note)?.Held);
        Assert.Equal([Number], Directory.GetFiles(_folder));
        Assert.Equal("7", File.ReadAllText(Number));
        if (!OperatingSystem.IsWindows()) Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(Number));
    }

    [Fact]
    public void SaysWhenItWasLeft()
    {
        // Long after the file was made: on Linux .NET never says that a file was made later than it was written.
        var written = new DateTime(2126, 1, 2, 3, 4, 5, DateTimeKind.Utc);
        new LastMemoryWriter(static () => 7).Write(Note);
        File.SetLastWriteTimeUtc(Number, written);

        Assert.Equal(new LastMemory(7, written), new LastMemoryReader().Read(Note));
    }

    [Theory]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("-5")]
    [InlineData("1.5")]
    [InlineData("many")]
    [InlineData("9223372036854775808")]
    [InlineData("0000000000000000000000000000000000000001")]
    public void NonsenseIsNotKnown(string text)
    {
        File.WriteAllText(Number, text);

        Assert.Null(new LastMemoryReader().Read(Note));
    }

    // It cannot be read, nor written.
    [Fact]
    public void AFolderInItsPlaceIsNoError()
    {
        Directory.CreateDirectory(Path.Combine(Number, "one"));

        new LastMemoryWriter(static () => 7).Write(Note);

        Assert.Null(new LastMemoryReader().Read(Note));
    }

    [Fact]
    public void NoFolderIsMadeForIt()
    {
        var folder = Path.Combine(_folder, "gone");

        new LastMemoryWriter(static () => 7).Write(Path.Combine(folder, "note.json"));

        Assert.False(Directory.Exists(folder));
        Assert.Null(new LastMemoryReader().Read(Path.Combine(folder, "note.json")));
    }

    [Theory]
    [InlineData(null, false, "7")]
    [InlineData("many", false, "7")]
    [InlineData("6", false, "7")]
    [InlineData("8", false, "8")]
    // It would stay old, and each build would start a process for which there is no room.
    [InlineData("8", true, "7")]
    public void ASmallOneDoesNotReplaceALargerOneThatStillCounts(string? before, bool isOld, string after)
    {
        if (before is not null) File.WriteAllText(Number, before);
        if (isOld) File.SetLastWriteTimeUtc(Number, _now.AddDays(-7).UtcDateTime);
        else if (before is not null) File.SetLastWriteTimeUtc(Number, _now.UtcDateTime);

        new LargerMemoryWriter(new LastMemoryWriter(static () => 7), new LastMemoryReader(), new LastMemoryChecker(this), static () => 7).Write(Note);

        Assert.Equal(after, File.ReadAllText(Number));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(24 * 60 - 1, true)]
    [InlineData(24 * 60, false)]
    // The clock was wrong.
    [InlineData(-24 * 60 + 1, true)]
    [InlineData(-24 * 60, false)]
    public void ANumberCountsForADay(int minutes, bool counts) => Assert.Equal(counts, new LastMemoryChecker(this).Check(new(7, _now.AddMinutes(-minutes))));

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("held", static () => new LastMemoryWriter(null!));
        var writer = new LastMemoryWriter(static () => 7);
        Assert.Throws<ArgumentNullException>("writer", static () => new LargerMemoryWriter(null!, new LastMemoryReader(), new LastMemoryChecker(System), static () => 7));
        Assert.Throws<ArgumentNullException>("last", () => new LargerMemoryWriter(writer, null!, new LastMemoryChecker(System), static () => 7));
        Assert.Throws<ArgumentNullException>("numbers", () => new LargerMemoryWriter(writer, new LastMemoryReader(), null!, static () => 7));
        Assert.Throws<ArgumentNullException>("clock", static () => new LastMemoryChecker(null!));
        Assert.Throws<ArgumentNullException>("held", () => new LargerMemoryWriter(writer, new LastMemoryReader(), new LastMemoryChecker(System), null!));
        Assert.Throws<ArgumentException>("notePath", static () => new LastMemoryWriter(static () => 7).Write(""));
        Assert.Throws<ArgumentException>("notePath", static () => new LastMemoryReader().Read(""));
    }
}
