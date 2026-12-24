// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Ported from dotnet/runtime v11.0.1's src/libraries/System.Formats.Tar/tests/TarFile/TarFile.ExtractToDirectory.File.Tests.cs,
// with the archives written as lists of entries and TUnit's assertions.

#if COVERAGE
extern alias coverage;
using coverage::System.Formats.Tar;
#else
using System.Formats.Tar;
#endif
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using TUnit.Assertions;
using TUnit.Core;

namespace NetWasm.System.Formats.Tar.Tests;

// Extraction keeps an archive's symbolic links inside the destination. A link whose target has a ".." segment is created
// last, once every entry is on disk, and is checked against where it really leads.
public sealed class TarLinkExtractionTests
{
    private static string NewRoot()
    {
        var path = Path.Combine(Path.GetTempPath(), "netwasm-tar-links-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(path, "dest"));
        return path;
    }

    private static PaxTarEntry Folder(string name) => new(TarEntryType.Directory, name);

    private static PaxTarEntry Link(string name, string target) => new(TarEntryType.SymbolicLink, name) { LinkName = target };

    private static PaxTarEntry Text(string name, string content) =>
        new(TarEntryType.RegularFile, name) { DataStream = new MemoryStream(Encoding.UTF8.GetBytes(content)) };

    // Both extraction paths, each into the destination under the given root.
    private static async Task Extract(string root, bool async, params PaxTarEntry[] entries)
    {
        using var archive = new MemoryStream();
        using (var writer = new TarWriter(archive, leaveOpen: true))
        {
            foreach (var entry in entries)
            {
                writer.WriteEntry(entry);
            }
        }

        archive.Position = 0;
        var destination = Path.Combine(root, "dest");
        if (async)
        {
            await TarFile.ExtractToDirectoryAsync(archive, destination, overwriteFiles: true);
        }
        else
        {
            TarFile.ExtractToDirectory(archive, destination, overwriteFiles: true);
        }
    }

    // What extraction threw. An IOException is the refusal; anything else fails the test by name.
    private static async Task<string> Refusal(string root, bool async, params PaxTarEntry[] entries)
    {
        try
        {
            await Extract(root, async, entries);
            return "extracted";
        }
        catch (Exception exception)
        {
            return exception is IOException ? "refused" : exception.ToString();
        }
    }

    private static string? Target(string root, params string[] path) =>
        new FileInfo(Path.Combine([root, "dest", .. path])).LinkTarget;

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task LinksThatLeaveTheDestinationAreRefused(bool async)
    {
        var root = NewRoot();
        await Assert.That(await Refusal(root, async, Link("link", "/tmp/outside"))).IsEqualTo("refused");
        await Assert.That(await Refusal(root, async, Link("link", "../outside"))).IsEqualTo("refused");
        await Assert.That(Directory.GetFileSystemEntries(Path.Combine(root, "dest")).Length).IsEqualTo(0);
        Directory.Delete(root, recursive: true);
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task ALinkThroughTheCurrentDirectoryCannotEscape(bool async)
    {
        var root = NewRoot();
        await Assert.That(await Refusal(root, async, Link("a", "."), Link("link", "a/../outside"))).IsEqualTo("refused");
        await Assert.That(Target(root, "link")).IsNull();
        Directory.Delete(root, recursive: true);
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task ChainedLinksCannotEscape(bool async)
    {
        var root = NewRoot();
        await Assert.That(await Refusal(root, async, Folder("a/"), Link("a/b", "."), Link("a/b/c", "."),
            Link("a/b/c/d", "../../outside"), Text("a/d/written.txt", "content"))).IsEqualTo("refused");
        await Assert.That(Directory.Exists(Path.Combine(root, "outside"))).IsFalse();
        Directory.Delete(root, recursive: true);
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task AnEntryCannotFollowADeferredLink(bool async)
    {
        var root = NewRoot();
        await Assert.That(await Refusal(root, async, Folder("a/"), Link("a/b", "."), Link("a/b/c", "."),
            Link("a/b/c/escape", "../../.."), Text("a/b/c/escape/written.txt", "content"))).IsEqualTo("refused");
        await Assert.That(File.Exists(Path.Combine(root, "written.txt"))).IsFalse();
        Directory.Delete(root, recursive: true);
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task DeferredLinksInsideTheDestinationAreCreated(bool async)
    {
        var root = NewRoot();
        var absolute = Path.Combine(root, "dest", "a", "..", "b");
        await Extract(root, async, Folder("a/"), Link("a/link", "../b"), Folder("b/"), Text("b/file.txt", "content"),
            Link("self", "."), Link("full", Path.Combine(root, "dest", "b")), Link("fullUp", absolute));
        await Assert.That(Target(root, "a", "link")).IsEqualTo("../b");
        await Assert.That(File.ReadAllText(Path.Combine(root, "dest", "a", "link", "file.txt"))).IsEqualTo("content");
        await Assert.That(Target(root, "self")).IsEqualTo(".");
        await Assert.That(Target(root, "full")).IsEqualTo(Path.Combine(root, "dest", "b"));
        await Assert.That(Target(root, "fullUp")).IsEqualTo(absolute);
        Directory.Delete(root, recursive: true);
    }

    [Test]
    public async Task DeferredLinksCanFollowAndCircleEachOther()
    {
        var root = NewRoot();
        await Extract(root, async: false, Folder("a/"), Folder("b/"), Folder("b/sub/"), Link("a/link1", "../b"),
            Link("a/link2", "link1/../b/sub"), Link("b/back", "../a"));
        await Assert.That(Target(root, "a", "link1")).IsEqualTo("../b");
        await Assert.That(Target(root, "a", "link2")).IsEqualTo("link1/../b/sub");
        await Assert.That(Target(root, "b", "back")).IsEqualTo("../a");

        await Extract(root, async: false, Folder("c/"), Folder("d/"), Link("c/one", "../d/two"), Link("d/two", "../c/one"));
        await Assert.That(Target(root, "c", "one")).IsEqualTo("../d/two");
        await Assert.That(Target(root, "d", "two")).IsEqualTo("../c/one");
        Directory.Delete(root, recursive: true);
    }

    // The second link passes the first one by another path to it, through "here".
    [Test]
    public async Task ADeferredLinkIsRecognizedByAnyPathToIt()
    {
        var root = NewRoot();
        await Assert.That(await Refusal(root, async: false, Folder("a/"), Folder("a/b/"), Link("a/here", "."),
            Link("a/b/up", "../.."), Link("out", "a/here/b/up/../outside"))).IsEqualTo("refused");
        await Assert.That(Target(root, "out")).IsNull();
        Directory.Delete(root, recursive: true);
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task ALaterEntryReplacesADeferredLink(bool async)
    {
        var root = NewRoot();
        await Extract(root, async, Folder("a/"), Folder("b/"), Folder("c/"), Link("a/link", "../b"), Link("a/link", "../c"),
            Link("a/file", "../b"), Text("a/file", "content"));
        await Assert.That(Target(root, "a", "link")).IsEqualTo("../c");
        await Assert.That(Target(root, "a", "file")).IsNull();
        await Assert.That(File.ReadAllText(Path.Combine(root, "dest", "a", "file"))).IsEqualTo("content");
        Directory.Delete(root, recursive: true);
    }

    // 16 bytes is the size of what NetWasm writes into a placeholder.
    [Test]
    public async Task FilesOfAPlaceholdersSizeAreOrdinaryFiles()
    {
        var root = NewRoot();
        await Extract(root, async: false, Folder("a/"), Text("a/sixteen", "0123456789abcdef"), Link("link", "a/../a/sixteen"));
        await Assert.That(Target(root, "link")).IsEqualTo("a/../a/sixteen");
        await Assert.That(File.ReadAllText(Path.Combine(root, "dest", "link"))).IsEqualTo("0123456789abcdef");
        Directory.Delete(root, recursive: true);
    }

    [Test]
    public async Task LinksAlreadyOnDiskWidenWhereADeferredLinkMayLead()
    {
        var root = NewRoot();
        Directory.CreateDirectory(Path.Combine(root, "external", "sub"));
        // A relative target: a WASI host follows no absolute one, which could lead out of the folders it grants.
        Directory.CreateSymbolicLink(Path.Combine(root, "dest", "ext"), Path.Combine("..", "external"));
        await Extract(root, async: false, Link("ext/sub/link", ".."));
        await Assert.That(new FileInfo(Path.Combine(root, "external", "sub", "link")).LinkTarget).IsEqualTo("..");
        await Assert.That(await Refusal(root, async: false, Link("ext/link", "../.."))).IsEqualTo("refused");
        Directory.Delete(root, recursive: true);
    }

    [Test]
    [Arguments("../b")]
    [Arguments("b")]
    public async Task ADanglingLinkAlreadyOnDiskIsReplaced(string target)
    {
        var root = NewRoot();
        Directory.CreateDirectory(Path.Combine(root, "dest", "a"));
        File.CreateSymbolicLink(Path.Combine(root, "dest", "a", "link"), "does_not_exist");
        await Extract(root, async: false, Folder("a/"), Link("a/link", target), Folder("b/"));
        await Assert.That(Target(root, "a", "link")).IsEqualTo(target);
        Directory.Delete(root, recursive: true);
    }

    // Following more than 40 links is refused, as on Linux.
    [Test]
    public async Task AChainOfTooManyDeferredLinksIsRefused()
    {
        var root = NewRoot();
        var entries = Enumerable.Range(0, 42).Select(index => Folder($"d{index}/"))
            .Append(Link("d0/link_0", "../d0"))
            .Concat(Enumerable.Range(1, 41).Select(index => Link($"d{index}/link_{index}", $"../d{index - 1}/link_{index - 1}")));
        await Assert.That(await Refusal(root, async: false, [.. entries])).IsEqualTo("refused");
        Directory.Delete(root, recursive: true);
    }
}
