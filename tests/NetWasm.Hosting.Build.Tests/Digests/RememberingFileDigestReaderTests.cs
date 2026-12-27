// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Hosting.Build.Digests;

namespace NetWasm.Hosting.Build.Tests.Digests;

public sealed class RememberingFileDigestReaderTests
{
    private static readonly DateTime Now = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
    private static readonly string A = Path.GetFullPath("a"), B = Path.GetFullPath("b");
    private readonly Files _files = new() { Stamp = new(10, Now.AddSeconds(-2)) };
    private readonly Notes _notes = new() { Kept = new Dictionary<string, RememberedDigest>() };

    // By its full path, however a build names it.
    [Fact]
    public void AFileThatDidNotChangeIsReadOnce()
    {
        Assert.Equal("digest 1 of " + A, Build("a"));
        Assert.Equal("digest 1 of " + A, Build(A));
        Assert.Equal("digest 2 of " + B, Build("b"));
        Assert.Equal([A, B], _notes.Kept!.Keys.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void ABuildReadsAFileItListsTwiceOnce()
    {
        var reader = Reader(new(_notes));

        Assert.Equal(reader.Read("a"), reader.Read("a"));
    }

    [Theory]
    [InlineData(11, -2)]
    [InlineData(10, -3)]
    public void AFileOfAnotherSizeOrTimeIsReadAgain(long length, int written)
    {
        Build("a");

        _files.Stamp = new(length, Now.AddSeconds(written));

        Assert.Equal("digest 2 of " + A, Build("a"));
        Assert.Equal("digest 2 of " + A, Build("a"));
    }

    // It can be written again with the same size within the time the file system tells apart.
    [Fact]
    public void AFileJustWrittenIsNotRemembered()
    {
        _files.Stamp = new(10, Now.AddSeconds(-2).AddTicks(1));

        Assert.Equal("digest 1 of " + A, Build("a"));
        Assert.Equal("digest 2 of " + A, Build("a"));
        Assert.Equal(0, _notes.Written);
    }

    [Fact]
    public void AFileWrittenWhileItIsReadIsReadAgain()
    {
        _files.Stamp = new(10, Now.AddSeconds(-9));
        _files.WhenRead = () => _files.Stamp = new(10, Now.AddSeconds(-5));

        Assert.Equal("digest 1 of " + A, Build("a"));
        Assert.Equal("digest 2 of " + A, Build("a"));
    }

    [Fact]
    public void AFileThatIsGoneLeavesTheNotes()
    {
        Build("a");
        _files.Gone = A;

        Build("b");

        Assert.Equal([B], _notes.Kept!.Keys);
    }

    [Fact]
    public void AFileThatCannotBeLookedAtIsNotRemembered()
    {
        _files.Gone = A;

        Assert.Equal("digest 1 of " + A, Build("a"));
        Assert.Equal("digest 2 of " + A, Build("a"));
        Assert.Equal(0, _notes.Written);
    }

    [Fact]
    public void ABuildThatReadsNothingNewWritesNoNotes()
    {
        Build("a");
        Build("a");
        Keeper(new(_notes)).Keep();

        Assert.Equal(1, _notes.Written);
    }

    [Fact]
    public void ABuildThatNotesNothingReadsEveryFile()
    {
        _notes.Kept = null;

        Assert.Equal("digest 1 of a", Build("a"));
        Assert.Equal("digest 2 of a", Build("a"));
        Assert.Equal((0, 0), (_files.Stamped, _notes.Written));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var (build, clock) = (new BuildFileDigests(_notes), new Clock());
        Assert.Throws<ArgumentNullException>("digests", () => new RememberingFileDigestReader(null!, _files, build, clock));
        Assert.Throws<ArgumentNullException>("stamps", () => new RememberingFileDigestReader(_files, null!, build, clock));
        Assert.Throws<ArgumentNullException>("build", () => new RememberingFileDigestReader(_files, _files, null!, clock));
        Assert.Throws<ArgumentNullException>("clock", () => new RememberingFileDigestReader(_files, _files, build, null!));
        Assert.Throws<ArgumentNullException>("build", () => new FileDigestKeeper(null!, _files, _notes));
        Assert.Throws<ArgumentNullException>("stamps", () => new FileDigestKeeper(build, null!, _notes));
        Assert.Throws<ArgumentNullException>("writer", () => new FileDigestKeeper(build, _files, null!));
        Assert.Throws<ArgumentNullException>("notes", () => new BuildFileDigests(null!));
        Assert.Throws<ArgumentException>("path", () => Reader(build).Read(" "));
        Assert.Throws<ArgumentException>("path", () => new FileDigestReader().Read(" "));
    }

    private string Build(string path)
    {
        var build = new BuildFileDigests(_notes);
        var digest = Reader(build).Read(path);
        Keeper(build).Keep();
        return digest;
    }

    private RememberingFileDigestReader Reader(BuildFileDigests build) => new(_files, _files, build, new Clock());

    private FileDigestKeeper Keeper(BuildFileDigests build) => new(build, _files, _notes);

    private sealed class Files : IFileDigestReader, IFileStampReader
    {
        private int _read;
        public FileStamp Stamp { get; set; }
        public Action? WhenRead { get; set; }
        public string? Gone { get; set; }
        public int Stamped { get; private set; }

        string IFileDigestReader.Read(string path)
        {
            WhenRead?.Invoke();
            return $"digest {++_read} of {path}";
        }

        FileStamp? IFileStampReader.Read(string path)
        {
            Stamped++;
            return path == Gone ? null : Stamp;
        }
    }

    private sealed class Notes : IFileDigestNotesReader, IFileDigestNotesWriter
    {
        public IReadOnlyDictionary<string, RememberedDigest>? Kept { get; set; }
        public int Written { get; private set; }

        public IReadOnlyDictionary<string, RememberedDigest>? Read() => Kept;

        public void Write(IReadOnlyDictionary<string, RememberedDigest> files)
        {
            Kept = files;
            Written++;
        }
    }

    private sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(Now);
    }
}
