// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Tests.LoadedCompilers;

public sealed class EndReasonTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("nwc-ended-").FullName;
    private readonly EndReasonWriter _writer = new();
    private readonly EndReasonTaker _taker = new();

    private string Note => Path.Combine(_folder, "loaded-compiler.json");

    private string Left => Path.Combine(_folder, "loaded-compiler.ended.txt");

    private string Told => Path.Combine(_folder, "loaded-compiler.ended-told.txt");

    [Fact]
    public void AReasonIsToldOnceAndStaysForAReport()
    {
        Assert.Null(_taker.Take(Note));
        _writer.Write(Note, "it failed with System.Exception: one\n   at A()\n   at B()");
        if (!OperatingSystem.IsWindows()) Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(Left));

        Assert.Equal(new("it failed with System.Exception: one", Told), _taker.Take(Note));

        Assert.Null(_taker.Take(Note));
        Assert.Equal([Told], Directory.GetFiles(_folder));
        Assert.EndsWith("at B()", File.ReadAllText(Told), StringComparison.Ordinal);
    }

    // The one that ended knows more than who finds it gone.
    [Fact]
    public void TheFirstReasonStaysUntilItIsTold()
    {
        _writer.Write(Note, "first");
        _writer.Write(Note, "second");

        Assert.Equal([Left], Directory.GetFiles(_folder));
        Assert.Equal(new("first", null), _taker.Take(Note));
        _writer.Write(Note, "third");
        Assert.Equal(new("third", null), _taker.Take(Note));
    }

    [Fact]
    public void AnEmptyFileTellsNothing()
    {
        File.WriteAllText(Left, "");

        Assert.Null(_taker.Take(Note));
    }

    // Nor does it end the process that has something to say.
    [Fact]
    public void WithoutAFolderNoneIsLeft()
    {
        var gone = Path.Combine(_folder, "gone", "loaded-compiler.json");

        _writer.Write(gone, "reason");

        Assert.Null(_taker.Take(gone));
        Assert.Empty(Directory.GetFileSystemEntries(_folder));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentException>("notePath", () => _writer.Write("", "reason"));
        Assert.Throws<ArgumentException>("reason", () => _writer.Write(Note, ""));
        Assert.Throws<ArgumentException>("notePath", () => _taker.Take(""));
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);
}
