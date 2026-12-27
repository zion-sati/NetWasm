// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Hosting.Build.Digests;

namespace NetWasm.Hosting.Build.Tests.Digests;

public sealed class FileDigestNotesTests
{
    private static readonly string Digest = new('a', 64);
    private static readonly RememberedDigest File1 = new(new(7, new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc).AddTicks(1)), Digest);

    [Fact]
    public void TheNextBuildReadsWhatOneWrote()
    {
        using var directory = TemporaryDirectory.Create();
        var path = Path.Combine(directory.Path, "obj", "digests.json");
        var files = new Dictionary<string, RememberedDigest> { ["/a\nb \"c\""] = File1, ["/d"] = File1 with { Digest = new('0', 64) } };

        new FileDigestNotesWriter(() => path).Write(new Dictionary<string, RememberedDigest>());
        new FileDigestNotesWriter(() => path).Write(files);

        Assert.Equal(files, new FileDigestNotesReader(() => path).Read());
        Assert.Equal([path], Directory.GetFiles(Path.GetDirectoryName(path)!));
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{\"Format\":1,\"Files\":{\"/a\":{")]
    [InlineData("\0\0\0\0")]
    [InlineData("{\"Format\":1}")]
    [InlineData("{\"Format\":1,\"Files\":{\"/a\":null}}")]
    [InlineData("{\"Format\":1,\"Files\":{\"/a\":{\"File\":{\"Length\":1,\"Written\":\"2026-12-01T00:00:00Z\"}}}}")]
    [InlineData("{\"Format\":1,\"Files\":{\"/a\":{\"File\":{\"Length\":1,\"Written\":\"2026-12-01T00:00:00Z\"},\"Digest\":\"aa\"}}}")]
    [InlineData("{\"Format\":1,\"Files\":{\"/a\":{\"File\":{\"Length\":1,\"Written\":\"2026-12-01T00:00:00Z\"},\"Digest\":\"AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA\"}}}")]
    public void DamagedNotesAreNone(string content)
    {
        using var directory = TemporaryDirectory.Create();
        var path = Path.Combine(directory.Path, "digests.json");
        File.WriteAllText(path, content);

        Assert.Empty(new FileDigestNotesReader(() => path).Read()!);
    }

    [Fact]
    public void NotesOfAnotherFormatAreNone()
    {
        using var directory = TemporaryDirectory.Create();
        var path = Path.Combine(directory.Path, "digests.json");
        new FileDigestNotesWriter(() => path).Write(new Dictionary<string, RememberedDigest> { ["/a"] = File1 });
        var content = File.ReadAllText(path);
        Assert.Contains("\"Format\":1", content, StringComparison.Ordinal);
        File.WriteAllText(path, content.Replace("\"Format\":1", "\"Format\":2", StringComparison.Ordinal));

        Assert.Empty(new FileDigestNotesReader(() => path).Read()!);
    }

    // They only save time.
    [Fact]
    public void NotesThatCannotBeReadOrWrittenAreNone()
    {
        using var directory = TemporaryDirectory.Create();
        var occupied = Path.Combine(directory.Path, "digests.json");
        Directory.CreateDirectory(Path.Combine(occupied, "in the way"));

        new FileDigestNotesWriter(() => occupied).Write(new Dictionary<string, RememberedDigest> { ["/a"] = File1 });

        Assert.Empty(new FileDigestNotesReader(() => occupied).Read()!);
        Assert.Empty(new FileDigestNotesReader(() => Path.Combine(directory.Path, "absent.json")).Read()!);
        Assert.Empty(Directory.GetFiles(directory.Path));
    }

    // A file stands where their folder should be.
    [Fact]
    public void NotesWhoseFolderCannotBeMadeAreNone()
    {
        using var directory = TemporaryDirectory.Create();
        var file = Path.Combine(directory.Path, "file");
        File.WriteAllText(file, "content");
        var path = Path.Combine(file, "obj", "digests.json");

        new FileDigestNotesWriter(() => path).Write(new Dictionary<string, RememberedDigest> { ["/a"] = File1 });

        Assert.Empty(new FileDigestNotesReader(() => path).Read()!);
        Assert.Equal([file], Directory.GetFiles(directory.Path));
    }

    [Fact]
    public void NotesInAFolderThatTakesNoChangesAreNone()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows() || System.Environment.IsPrivilegedProcess, "A folder's mode keeps nobody out there.");
        using var directory = TemporaryDirectory.Create();
        var path = Path.Combine(directory.Path, "digests.json");
        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(directory.Path, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        try
        {
            new FileDigestNotesWriter(() => path).Write(new Dictionary<string, RememberedDigest> { ["/a"] = File1 });

            Assert.Empty(new FileDigestNotesReader(() => path).Read()!);
        }
        finally
        {
            if (!OperatingSystem.IsWindows())
                File.SetUnixFileMode(directory.Path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void ABuildWithoutAPathHasNoNotes(string? path)
    {
        new FileDigestNotesWriter(() => path).Write(new Dictionary<string, RememberedDigest>());

        Assert.Null(new FileDigestNotesReader(() => path).Read());
        Assert.Throws<ArgumentNullException>(nameof(path), () => new FileDigestNotesReader(null!));
        Assert.Throws<ArgumentNullException>(nameof(path), () => new FileDigestNotesWriter(null!));
        Assert.Throws<ArgumentNullException>("files", () => new FileDigestNotesWriter(() => path).Write(null!));
    }

    // On real files, through the reader the build's tasks use.
    [Fact]
    public void ARewrittenFileHasItsNewDigest()
    {
        using var directory = TemporaryDirectory.Create();
        var (module, notes) = (Path.Combine(directory.Path, "App.wasm"), Path.Combine(directory.Path, "digests.json"));
        string Build()
        {
            var (reader, keeper) = RememberedFileDigestsFactory.Create(() => notes);
            var digest = reader.Read(module);
            keeper.Keep();
            return digest;
        }
        File.WriteAllText(module, "one");
        File.SetLastWriteTimeUtc(module, DateTime.UtcNow.AddMinutes(-2));

        var one = Build();
        Assert.Equal(one, new FileDigestNotesReader(() => notes).Read()![module].Digest);
        Assert.Equal(new FileDigestReader().Read(module), one);
        File.WriteAllText(module, "two");

        Assert.Equal(new FileDigestReader().Read(module), Build());
        Assert.NotEqual(one, Build());
    }

    // The link stays as it is when the file it leads to is written.
    [Fact]
    public void ALinkHasTheTimeOfItsFile()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "A link needs a right there that a user does not have.");
        using var directory = TemporaryDirectory.Create();
        var (file, link) = (Path.Combine(directory.Path, "file"), Path.Combine(directory.Path, "link"));
        File.WriteAllText(file, "content");
        File.CreateSymbolicLink(link, file);
        File.SetLastWriteTimeUtc(file, new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc));

        Assert.Equal(new FileStamp(7, new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc)), new FileStampReader().Read(link));
        File.Delete(file);
        Assert.Null(new FileStampReader().Read(link));
        Assert.Null(new FileStampReader().Read(file));
    }
}
