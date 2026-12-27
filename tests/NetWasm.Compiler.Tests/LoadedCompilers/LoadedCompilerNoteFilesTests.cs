// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Tests.LoadedCompilers;

public sealed class LoadedCompilerNoteFilesTests : IDisposable
{
    private const string Content = """{"Name":"0123456789abcdef0123456789abcdef","Process":{"Id":7,"Started":"2026-12-27T00:00:00Z","Program":"/tools/nwc"}}""";
    private readonly string _folder = Directory.CreateTempSubdirectory("netwasm-note-").FullName;
    private readonly LoadedCompilerNoteFileReader _reader = new(new FileAttempts(1, TimeSpan.Zero));
    private readonly LoadedCompilerNoteFileDeleter _deleter = new(new FileAttempts(1, TimeSpan.Zero));
    private readonly LoadedCompilerNoteFileRestorer _restorer = new(new FileAttempts(1, TimeSpan.Zero));

    private string Note => Path.Combine(_folder, "loaded-compiler.json");

    [Fact]
    public void ReadsAFile()
    {
        File.WriteAllText(Note, Content);

        var file = _reader.Read(Note)!;

        Assert.Equal("0123456789abcdef0123456789abcdef", file.Note!.Name);
        Assert.Equal(Content.Length, file.Content!.Value.Length);
        Assert.Equal(OperatingSystem.IsWindows(), file.Mode is null);
    }

    [Fact]
    public void ADamagedFileIsThere()
    {
        File.WriteAllText(Note, "{");

        var file = _reader.Read(Note)!;

        Assert.Null(file.Note);
        Assert.NotNull(file.Content);
    }

    [Fact]
    public void WhereNoneIsThereIsNoneToDelete()
    {
        Assert.Null(_reader.Read(Note));
        Assert.Null(_reader.Read(Path.Combine(_folder, "none", "note")));
        Assert.True(_deleter.Delete(Note));
        Assert.True(_deleter.Delete(Path.Combine(_folder, "none", "note")));
    }

    // Windows refuses a file that somebody has open, and Linux and macOS one without the right to it.
    [Fact]
    public void ARefusedFileIsThereWithoutContent()
    {
        File.WriteAllText(Note, Content);
        using var refusal = Refusal.Of(Note);

        Assert.Equal(new LoadedCompilerNoteFile(null, null, null), _reader.Read(Note));
    }

    [Fact]
    public void ARefusedFileStays()
    {
        File.WriteAllText(Note, Content);
        using (Refusal.OfItsFolder(Note))
        {
            Assert.False(_deleter.Delete(Note));
        }

        Assert.True(File.Exists(Note));
        Assert.True(_deleter.Delete(Note));
        Assert.False(File.Exists(Note));
    }

    // Whatever the user's mask allows a new file.
    [Fact]
    public void AFileComesBackAsItWas()
    {
        const UnixFileMode mode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupWrite | UnixFileMode.OtherWrite;
        File.WriteAllText(Note, Content);
        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(Note, mode);
        var file = _reader.Read(Note)!;
        Assert.True(_deleter.Delete(Note));

        _restorer.Restore(Note, file);

        Assert.Equal(Content, File.ReadAllText(Note));
        if (!OperatingSystem.IsWindows()) Assert.Equal(mode, File.GetUnixFileMode(Note));
    }

    // Another build left it while this one waited.
    [Fact]
    public void ALaterFileIsNotReplaced()
    {
        File.WriteAllText(Note, Content);
        var file = _reader.Read(Note)!;
        File.WriteAllText(Note, "a later one");

        _restorer.Restore(Note, file);

        Assert.Equal("a later one", File.ReadAllText(Note));
    }

    [Fact]
    public void AFolderThatIsGoneIsNotMadeAgain()
    {
        File.WriteAllText(Note, Content);
        var file = _reader.Read(Note)!;

        _restorer.Restore(Path.Combine(_folder, "none", "note"), file);

        Assert.False(Directory.Exists(Path.Combine(_folder, "none")));
    }

    // A virus scanner has it open, or another process replaces it.
    [Fact]
    public void AFileThatIsHeldForAMomentIsTriedAgain()
    {
        File.WriteAllText(Note, Content);
        var attempts = new FileAttempts(600, TimeSpan.FromMilliseconds(50));

        Assert.NotNull(LetGo(Refusal.Of(Note), () => new LoadedCompilerNoteFileReader(attempts).Read(Note))!.Content);
        Assert.True(LetGo(Refusal.OfItsFolder(Note), () => new LoadedCompilerNoteFileDeleter(attempts).Delete(Note)));

        static T LetGo<T>(IDisposable held, Func<T> work)
        {
            using var letGo = new Timer(_ => held.Dispose(), null, TimeSpan.FromMilliseconds(200), Timeout.InfiniteTimeSpan);
            return work();
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void WorkThatIsRefusedIsTriedSoOften(int times)
    {
        var tried = 0;

        Assert.False(new FileAttempts(times, TimeSpan.Zero).Try(() =>
        {
            tried++;
            throw new UnauthorizedAccessException();
        }));

        Assert.Equal(times, tried);
        Assert.True(new FileAttempts(times, TimeSpan.Zero).Try(static () => { }));
        Assert.Throws<InvalidOperationException>(() => new FileAttempts(times, TimeSpan.Zero).Try(static () => throw new InvalidOperationException()));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("attempts", () => new LoadedCompilerNoteFileReader(null!));
        Assert.Throws<ArgumentNullException>("attempts", () => new LoadedCompilerNoteFileDeleter(null!));
        Assert.Throws<ArgumentNullException>("attempts", () => new LoadedCompilerNoteFileRestorer(null!));
        Assert.Throws<ArgumentNullException>("work", () => new FileAttempts(1, TimeSpan.Zero).Try(null!));
        Assert.Throws<ArgumentException>("path", () => _reader.Read(""));
        Assert.Throws<ArgumentException>("path", () => _deleter.Delete(""));
        Assert.Throws<ArgumentException>("path", () => _restorer.Restore("", new(null, null, null)));
        Assert.Throws<ArgumentNullException>("file", () => _restorer.Restore(Note, null!));
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    // The administrator is refused nothing on Linux and macOS.
    private static class Refusal
    {
        public static IDisposable Of(string file)
        {
            if (OperatingSystem.IsWindows()) return new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None);
            Assert.SkipWhen(Environment.IsPrivilegedProcess, "Needs a user who may not do everything.");
            return new Mode(file, UnixFileMode.None);
        }

        public static IDisposable OfItsFolder(string file)
        {
            if (OperatingSystem.IsWindows()) return new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read);
            Assert.SkipWhen(Environment.IsPrivilegedProcess, "Needs a user who may not do everything.");
            return new Mode(Path.GetDirectoryName(file)!, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        }

        private sealed class Mode : IDisposable
        {
            private readonly string _path;
            private readonly UnixFileMode _before;

            public Mode(string path, UnixFileMode mode)
            {
                if (OperatingSystem.IsWindows()) throw new NotSupportedException();
                (_path, _before) = (path, File.GetUnixFileMode(path));
                File.SetUnixFileMode(path, mode);
            }

            public void Dispose()
            {
                if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(_path, _before);
            }
        }
    }
}
