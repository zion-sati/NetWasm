// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.LoadedCompilers;
using NetWasm.FastEdits.Builds;
using NetWasm.FastEdits.HandOvers;

namespace NetWasm.FastEdits.Tests.Builds;

public sealed class BuildStarterTests : IDisposable, IFileLocker, IEditProcessEnder, IEditFolderCleaner
{
    private readonly TestFolder _folder = new();
    private readonly FileLocker _locks = new(new FileLockFactory(), TimeProvider.System);
    private readonly List<string> _locked = [];
    private readonly string _edits;
    private readonly string _module;
    private readonly string _note;
    private readonly List<string> _ended = [];
    private string? _held;
    private bool _endsHolder;
    private Exception? _refusal;
    private Action _whenLocked = static () => { };
    private Action _whenCleaned = static () => { };

    public BuildStarterTests()
    {
        _edits = Path.Combine(_folder.Root, "obj", "edits");
        _note = Path.Combine(_edits, "fast-edit.json");
        _module = _folder.Write("App.wasm", "module");
    }

    public void Dispose() => _folder.Dispose();

    IFileLock? IFileLocker.Lock(string path, TimeSpan limit)
    {
        Assert.Equal(TimeSpan.FromSeconds(_ended.Count == 0 || path.EndsWith("nwc.lock", StringComparison.Ordinal) ? 15 : 1), limit);
        _locked.Add(Path.GetFileName(path));
        _whenLocked();
        if (_refusal is not null && Path.GetFileName(path) == _held) throw _refusal;
        return Path.GetFileName(path) == _held ? null : _locks.Lock(path, TimeSpan.Zero);
    }

    void IEditProcessEnder.End(string folder)
    {
        _ended.Add(folder);
        if (_endsHolder) _held = null;
    }

    void IEditFolderCleaner.Clean(string folder, string? but)
    {
        _whenCleaned();
        new EditFolderCleaner().Clean(folder, but);
    }

    private string Start() => new BuildStarter(this, this, this).Start(_edits, _module);

    private string Edit(string name = "0123456789abcdef0123456789abcdef") => _folder.Write($"obj/edits/{name}/App.dll", "edit");

    private string[] Left() => [.. Directory.GetFileSystemEntries(_edits).Select(static path => Path.GetFileName(path)).Order(StringComparer.Ordinal)];

    [Fact]
    public void LeavesItsMarkInAFolderOfTheUser()
    {
        var identity = Start();

        Assert.True(EditFolderName.Is(identity));
        Assert.Equal(new[] { identity + ".build", "edit.lock", "nwc.lock" }.Order(StringComparer.Ordinal), Left());
        Assert.True(File.Exists(_module));
        if (OperatingSystem.IsWindows()) return;
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, File.GetUnixFileMode(_edits));
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(Path.Combine(_edits, identity + ".build")));
    }

    [Fact]
    public void TakesThePlaceOfTheBuildBefore()
    {
        var first = Start();
        _folder.Write("obj/edits/fast-edit.json", "{}");

        var second = Start();

        Assert.NotEqual(first, second);
        Assert.Equal(new[] { second + ".build", "edit.lock", "nwc.lock" }.Order(StringComparer.Ordinal), Left());
    }

    // An edit that has the lock would go on if it still found it.
    [Fact]
    public void DeletesTheNoteBeforeItWaits()
    {
        _folder.Write("obj/edits/fast-edit.json", "{}");
        _whenLocked = () => Assert.False(File.Exists(_note));

        Start();

        Assert.Equal(["edit.lock", "nwc.lock"], _locked);
        Assert.Empty(_ended);
    }

    [Fact]
    public void ANoteThatAnotherBuildWroteMeanwhileGoesToo()
    {
        _whenLocked = () => _folder.Write("obj/edits/fast-edit.json", "{}");

        Start();

        Assert.False(File.Exists(_note));
    }

    [Theory]
    [InlineData("edit.lock")]
    [InlineData("nwc.lock")]
    public void WritesNothingWhileAnEditDoes(string held)
    {
        _held = held;
        var edit = Edit();

        Says(held);

        Assert.True(File.Exists(edit) && File.Exists(_module));
        Assert.DoesNotContain(Left(), static name => name.EndsWith(".build", StringComparison.Ordinal));
        // The other one is free again.
        using var free = _locks.Lock(Path.Combine(_edits, "edit.lock"), TimeSpan.Zero);
        Assert.NotNull(free);
    }

    // It is of another user, whose edit may be running. That is no reason to take it for free, or to end what this user has.
    [Theory]
    [InlineData("edit.lock")]
    [InlineData("nwc.lock")]
    public void ARefusedLockIsNotFree(string held)
    {
        (_held, _refusal) = (held, new UnauthorizedAccessException());
        var edit = Edit();

        Assert.Same(_refusal, Says(held).InnerException);

        Assert.True(File.Exists(edit) && File.Exists(_module));
        Assert.Empty(_ended);
    }

    [Theory]
    [InlineData("edit.lock")]
    [InlineData("nwc.lock")]
    public void AFileThatCannotBeOpenedIsNotFree(string name)
    {
        Assert.SkipWhen(OperatingSystem.IsWindows() || Environment.IsPrivilegedProcess, "This user may open every file.");
        var edit = Edit();
        var file = _folder.Write("obj/edits/" + name, "");
        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(file, UnixFileMode.None);

        Says(name);

        Assert.True(File.Exists(edit) && File.Exists(_module));
        Assert.DoesNotContain(Left(), static name => name.EndsWith(".build", StringComparison.Ordinal));
    }

    // Which file it is, and what helps.
    private IOException Says(string held)
    {
        var failure = Assert.Throws<IOException>(() => Start());
        Assert.StartsWith(Path.Combine(_edits, held) + " can't be locked", failure.Message, StringComparison.Ordinal);
        Assert.Contains("delete the file", failure.Message, StringComparison.Ordinal);
        return failure;
    }

    [Fact]
    public void EndsAnEditThatTakesTooLong()
    {
        (_held, _endsHolder) = ("edit.lock", true);

        Assert.NotNull(Start());

        Assert.Equal([_edits], _ended);
        Assert.Equal(["edit.lock", "edit.lock", "nwc.lock"], _locked);
    }

    // Stopped between the two, the next build still has an edit that tells it to run nwc.
    [Fact]
    public void AfterAnEditNwcHasToRun()
    {
        var edit = Edit();
        _whenCleaned = () => Assert.Equal((false, true), (File.Exists(_module), File.Exists(edit)));

        Start();

        Assert.Equal((false, false), (File.Exists(_module), Directory.Exists(Path.GetDirectoryName(edit))));
    }

    // Someone deleted a part of obj. No build could end the edits any more if that stopped it.
    [Fact]
    public void NwcRunsAnywayWhereItsFolderIsGone()
    {
        var edit = Edit();

        var identity = new BuildStarter(this, this, this).Start(_edits, Path.Combine(_folder.Root, "gone", "App.wasm"));

        Assert.True(EditFolderName.Is(identity));
        Assert.False(Directory.Exists(Path.GetDirectoryName(edit)));
    }

    [Fact]
    public void AnotherFolderIsNoEdit()
    {
        var other = Edit("other");

        Start();

        Assert.True(File.Exists(other) && File.Exists(_module));
    }

    [Fact]
    public void NeedsBothPaths()
    {
        Assert.Throws<ArgumentException>("folder", () => new BuildStarter(this, this, this).Start("", _module));
        Assert.Throws<ArgumentException>("output", () => new BuildStarter(this, this, this).Start(_edits, ""));
    }
}
