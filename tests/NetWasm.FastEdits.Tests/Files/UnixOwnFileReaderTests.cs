// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.FastEdits.Files;

namespace NetWasm.FastEdits.Tests.Files;

public sealed class UnixOwnFileReaderTests : IDisposable
{
    private const UnixFileMode Folder = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;
    private const UnixFileMode File = UnixFileMode.UserRead | UnixFileMode.UserWrite;

    private readonly TestFolder _folder = new();
    private readonly string _path;

    public UnixOwnFileReaderTests()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows has other rules.");
        _path = _folder.Write("own/note.json", "text");
        Mode(Path.GetDirectoryName(_path)!, Folder);
        Mode(_path, File);
    }

    public void Dispose() => _folder.Dispose();

    private static void Mode(string path, UnixFileMode mode)
    {
        if (!OperatingSystem.IsWindows()) System.IO.File.SetUnixFileMode(path, mode);
    }

    private static OwnFile? Read(string path, int longest = 4) => OperatingSystem.IsWindows() ? null : new UnixOwnFileReader().Read(path, longest);

    [Fact]
    public void ReadsAFileOfTheUser()
    {
        var file = Read(_path);

        Assert.Equal("text"u8.ToArray(), file!.Content);
        Assert.Equal(new FileStateReader().Read(_path), file.State);
    }

    [Fact]
    public void ALongerFileIsNone() => Assert.Null(Read(_path, 3));

    [Theory]
    [InlineData(UnixFileMode.GroupRead)]
    [InlineData(UnixFileMode.GroupWrite)]
    [InlineData(UnixFileMode.OtherRead)]
    [InlineData(UnixFileMode.OtherWrite)]
    public void AFileOrFolderForOthersIsNone(UnixFileMode mode)
    {
        Mode(_path, File | mode);
        Assert.Null(Read(_path));
        Mode(_path, File);
        Assert.NotNull(Read(_path));

        Mode(Path.GetDirectoryName(_path)!, Folder | mode);
        Assert.Null(Read(_path));
    }

    [Fact]
    public void ALinkIsNone()
    {
        System.IO.File.CreateSymbolicLink(Path.Combine(_folder.Root, "own", "link.json"), _path);
        Directory.CreateSymbolicLink(Path.Combine(_folder.Root, "linked"), Path.GetDirectoryName(_path)!);

        Assert.Null(Read(Path.Combine(_folder.Root, "own", "link.json")));
        Assert.Null(Read(Path.Combine(_folder.Root, "linked", "note.json")));
    }

    [Fact]
    public void WhatCannotBeOpenedIsNone()
    {
        Assert.Null(Read(Path.Combine(_folder.Root, "own", "none.json")));
        Assert.Null(Read(Path.Combine(_folder.Root, "none", "note.json")));
        // The super user may read it all the same.
        Assert.SkipWhen(Environment.IsPrivilegedProcess, "This user can open every file.");
        Mode(_path, UnixFileMode.None);
        Assert.Null(Read(_path));
    }

    [Fact]
    public void NeedsAPathAndALength()
    {
        Assert.Throws<ArgumentException>("path", static () => Read(""));
        Assert.Throws<ArgumentOutOfRangeException>("longest", () => Read(_path, 0));
    }

    // Where nobody can tell yet whose file it is.
    [Fact]
    public void WithoutModesNoFileIsTheUsers() => Assert.Null(new NoOwnFileReader().Read(_path, 100));
}
