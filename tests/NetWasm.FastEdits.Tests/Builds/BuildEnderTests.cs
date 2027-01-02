// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.Json;
using NetWasm.Compiler.LoadedCompilers;
using NetWasm.FastEdits.Builds;
using NetWasm.FastEdits.HandOvers;
using NetWasm.FastEdits.Hosting;
using NetWasm.FastEdits.Sessions;

namespace NetWasm.FastEdits.Tests.Builds;

public sealed class BuildEnderTests : IDisposable, IFileLocker, IEditProcessEnder
{
    private readonly TestFolder _folder = new();
    private readonly FileLocker _locks = new(new FileLockFactory(), TimeProvider.System);
    private readonly string _edits;
    private readonly string _note;
    private bool _isHeld;

    public BuildEnderTests() => (_edits, _note) = (Path.Combine(_folder.Root, "edits"), Path.Combine(_folder.Root, "edits", "fast-edit.json"));

    public void Dispose() => _folder.Dispose();

    IFileLock? IFileLocker.Lock(string path, TimeSpan limit)
    {
        Assert.Equal((Path.Combine(_edits, "edit.lock"), TimeSpan.FromSeconds(15)), (path, limit));
        return _isHeld ? null : _locks.Lock(path, TimeSpan.Zero);
    }

    void IEditProcessEnder.End(string folder) => Assert.Fail("Nothing holds the lock.");

    private string Start() => new BuildStarter(_locks, this, new EditFolderCleaner()).Start(_edits, Path.Combine(_folder.Root, "App.wasm"));

    private void End(string identity) => new BuildEnder(this).End(_edits, Note(identity));

    private static SessionNote Note(string identity) =>
        new(identity, null!, "/sdk", "", [], "", "", default, "", null, null!, [], "", [], []);

    [Fact]
    public void LeavesANoteThatOnlyTheUserReads()
    {
        var identity = Start();
        // Of a build that was stopped.
        _folder.Write("edits/fast-edit.json.new", "longer than the new one ".PadRight(5000));

        End(identity);

        Assert.Equal((identity, "/sdk"), JsonSerializer.Deserialize(File.ReadAllBytes(_note), SessionNoteJsonContext.Default.SessionNote) is { } read ? (read.Identity, read.CompilerFolder) : default);
        Assert.False(File.Exists(_note + ".new"));
        if (!OperatingSystem.IsWindows()) Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(_note));
    }

    [Fact]
    public void AfterAnotherBuildStartedOnlyThatOneAllowsEdits()
    {
        var first = Start();
        var second = Start();

        End(first);
        Assert.False(File.Exists(_note));

        End(second);
        Assert.True(File.Exists(_note));
    }

    [Fact]
    public void WithoutTheLockThereAreNoEdits()
    {
        var identity = Start();
        _isHeld = true;

        End(identity);

        Assert.False(File.Exists(_note));
    }

    [Fact]
    public void AfterACleanThereAreNoEdits()
    {
        var identity = Start();
        Directory.Delete(_edits, recursive: true);

        End(identity);

        Assert.False(Directory.Exists(_edits));
    }

    [Fact]
    public void NeedsAFolderAndANote()
    {
        Assert.Throws<ArgumentException>("folder", () => new BuildEnder(this).End("", Note("one")));
        Assert.Throws<ArgumentNullException>("note", () => new BuildEnder(this).End(_edits, null!));
    }
}
