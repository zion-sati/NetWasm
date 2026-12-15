// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

#if COVERAGE
extern alias coverage;
using coverage::System.Formats.Tar;
#else
using System.Formats.Tar;
#endif
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using TUnit.Assertions;
using TUnit.Core;

namespace NetWasm.System.Formats.Tar.Tests;

// TarFile, TarWriter.WriteEntry from a file and TarEntry.ExtractToFile over the file system (WASI 0.3 on NetWasm, in
// the private /tmp test hosts grant). NetWasm's files have no permissions, owners, hard links or devices: the
// NETWASM blocks check what it writes and throws instead (COVERAGE runs the port's source on desktop, so those
// blocks hold there too).
public sealed class TarFileTests
{
#if NETWASM || COVERAGE
    private static readonly bool Port = true;
#else
    private static readonly bool Port = false;
#endif

    private static readonly DateTime Stamp = new(2024, 5, 6, 7, 8, 9, DateTimeKind.Utc);

    private static string NewDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), "netwasm-tar-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    private static string Tree(string root)
    {
        var source = Path.Combine(root, "source");
        Directory.CreateDirectory(Path.Combine(source, "sub", "deeper"));
        Directory.CreateDirectory(Path.Combine(source, "empty"));
        File.WriteAllText(Path.Combine(source, "a.txt"), "alpha");
        File.WriteAllBytes(Path.Combine(source, "sub", "b.bin"), [1, 2, 3, 4]);
        File.WriteAllText(Path.Combine(source, "sub", "deeper", "c.txt"), new string('c', 1500));
        File.SetLastWriteTimeUtc(Path.Combine(source, "a.txt"), Stamp);
        return source;
    }

    private static string Snapshot(string directory) => string.Join("|",
        Directory.GetFileSystemEntries(directory, "*", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(directory, path).Replace('\\', '/') +
                (File.Exists(path) ? "=" + Convert.ToHexString(File.ReadAllBytes(path)) : "/"))
            .Order(StringComparer.Ordinal));

    private static List<TarEntry> Entries(Stream archive)
    {
        archive.Position = 0;
        var entries = new List<TarEntry>();
        using var reader = new TarReader(archive, leaveOpen: true);
        while (reader.GetNextEntry() is { } entry)
        {
            entries.Add(entry);
        }

        archive.Position = 0;
        return entries;
    }

    private static string Names(IEnumerable<TarEntry> entries) =>
        string.Join("|", entries.Select(entry => entry.Name + ":" + entry.EntryType).Order(StringComparer.Ordinal));

    [Test]
    public async Task DirectoriesRoundTripThroughStreams()
    {
        var root = NewDirectory();
        try
        {
            var source = Tree(root);
            var archive = new MemoryStream();
            TarFile.CreateFromDirectory(source, archive, includeBaseDirectory: false);
            var entries = Entries(archive);

            await Assert.That(Names(entries)).IsEqualTo(
                "a.txt:RegularFile|empty/:Directory|sub/:Directory|sub/b.bin:RegularFile|sub/deeper/:Directory|sub/deeper/c.txt:RegularFile");
            await Assert.That(entries.All(entry => entry.Format == TarEntryFormat.Pax)).IsTrue();
            var a = entries.Single(entry => entry.Name == "a.txt");
            await Assert.That(a.ModificationTime).IsEqualTo(new DateTimeOffset(Stamp));
            await Assert.That(a.Length).IsEqualTo(5L);

            var target = Path.Combine(root, "target");
            Directory.CreateDirectory(target);
            TarFile.ExtractToDirectory(archive, target, overwriteFiles: false);

            await Assert.That(Snapshot(target)).IsEqualTo(Snapshot(source));
            await Assert.That(File.GetLastWriteTimeUtc(Path.Combine(target, "a.txt"))).IsEqualTo(Stamp);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Test]
    [Arguments("V7")]
    [Arguments("Ustar")]
    [Arguments("Gnu")]
    public async Task DirectoriesRoundTripThroughFilesInEachFormat(string formatName)
    {
        var format = TarStreamTests.ParseFormat(formatName);
        var root = NewDirectory();
        try
        {
            var source = Tree(root);
            var archivePath = Path.Combine(root, "tree.tar");
            TarFile.CreateFromDirectory(source, archivePath, includeBaseDirectory: true, format);

            using (var archive = File.OpenRead(archivePath))
            {
                var entries = Entries(archive);
                await Assert.That(entries.All(entry => entry.Format == format)).IsTrue();
                await Assert.That(entries.Any(entry => entry.Name == "source/sub/deeper/c.txt")).IsTrue();
            }

            var target = Path.Combine(root, "target");
            Directory.CreateDirectory(target);
            TarFile.ExtractToDirectory(archivePath, target, overwriteFiles: false);
            await Assert.That(Snapshot(Path.Combine(target, "source"))).IsEqualTo(Snapshot(source));

            // Existing files are kept unless overwriting is asked for.
            await Assert.That(() => TarFile.ExtractToDirectory(archivePath, target, overwriteFiles: false)).Throws<IOException>();
            File.WriteAllText(Path.Combine(target, "source", "a.txt"), "changed");
            TarFile.ExtractToDirectory(archivePath, target, overwriteFiles: true);
            await Assert.That(File.ReadAllText(Path.Combine(target, "source", "a.txt"))).IsEqualTo("alpha");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Test]
    public async Task AsyncCreateAndExtractMatchSync()
    {
        var root = NewDirectory();
        try
        {
            var source = Tree(root);
            var archivePath = Path.Combine(root, "tree.tar");
            await TarFile.CreateFromDirectoryAsync(source, archivePath, includeBaseDirectory: false);

            var target = Path.Combine(root, "target");
            Directory.CreateDirectory(target);
            await TarFile.ExtractToDirectoryAsync(archivePath, target, overwriteFiles: false);
            await Assert.That(Snapshot(target)).IsEqualTo(Snapshot(source));

            var stream = new MemoryStream();
            await TarFile.CreateFromDirectoryAsync(source, stream, includeBaseDirectory: false, TarEntryFormat.Ustar);
            var streamTarget = Path.Combine(root, "stream-target");
            Directory.CreateDirectory(streamTarget);
            stream.Position = 0;
            await TarFile.ExtractToDirectoryAsync(stream, streamTarget, new TarExtractOptions { OverwriteFiles = true });
            await Assert.That(Snapshot(streamTarget)).IsEqualTo(Snapshot(source));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    // What an entry built from a file says about it: on NetWasm, the mode its file system reports and no owner.
    [Test]
    public async Task EntriesFromFilesCarryNetWasmsMetadata()
    {
        var root = NewDirectory();
        try
        {
            var source = Tree(root);
            var archive = new MemoryStream();
            using (var writer = new TarWriter(archive, TarEntryFormat.Gnu, leaveOpen: true))
            {
                writer.WriteEntry(Path.Combine(source, "a.txt"), "renamed.txt");
                writer.WriteEntry(Path.Combine(source, "sub"), entryName: null);
                await writer.WriteEntryAsync(Path.Combine(source, "sub", "b.bin"), "b.bin");
                await Assert.That(() => writer.WriteEntry(Path.Combine(source, "missing"), "missing")).Throws<FileNotFoundException>();
            }

            var entries = Entries(archive);
            await Assert.That(Names(entries)).IsEqualTo("b.bin:RegularFile|renamed.txt:RegularFile|sub:Directory");
            var file = (GnuTarEntry)entries.Single(entry => entry.Name == "renamed.txt");
            await Assert.That(file.ModificationTime).IsEqualTo(new DateTimeOffset(Stamp));
            await Assert.That(file.AccessTime).IsEqualTo(default(DateTimeOffset));
#if NETWASM
            // NetWasm reports rw-rw-rw- and rwxrwxrwx; entries record them without group and other write, as a 022 umask
            // would. The effective user (0) owns both and has no name.
            await Assert.That(Convert.ToString((int)file.Mode, 8)).IsEqualTo("644");
            await Assert.That(Convert.ToString((int)entries.Single(entry => entry.Name == "sub").Mode, 8)).IsEqualTo("755");
            await Assert.That(file.Uid).IsEqualTo(0);
            await Assert.That(file.Gid).IsEqualTo(0);
            await Assert.That(file.UserName).IsEqualTo(string.Empty);
            await Assert.That(file.GroupName).IsEqualTo(string.Empty);
#endif

            // An entry from a file can be written to another archive after the first is read.
            var target = Path.Combine(root, "single.txt");
            file.ExtractToFile(target, overwrite: false);
            await Assert.That(File.Exists(target)).IsTrue();
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Test]
    public async Task EntriesExtractToFiles()
    {
        var root = NewDirectory();
        try
        {
            var archive = new MemoryStream();
            using (var writer = new TarWriter(archive, TarEntryFormat.Pax, leaveOpen: true))
            {
                var file = new PaxTarEntry(TarEntryType.RegularFile, "file.txt")
                {
                    DataStream = new MemoryStream(Encoding.UTF8.GetBytes("extracted")),
                    ModificationTime = new DateTimeOffset(Stamp),
                    Mode = UnixFileMode.UserRead,
                };
                writer.WriteEntry(file);
                writer.WriteEntry(new PaxTarEntry(TarEntryType.Directory, "dir/"));
            }

            var entries = Entries(archive);
            var path = Path.Combine(root, "out.txt");
            entries[0].ExtractToFile(path, overwrite: false);
            await Assert.That(File.ReadAllText(path)).IsEqualTo("extracted");
            await Assert.That(File.GetLastWriteTimeUtc(path)).IsEqualTo(Stamp);
            await Assert.That(() => entries[0].ExtractToFile(path, overwrite: false)).Throws<IOException>();
            File.SetAttributes(path, FileAttributes.Normal);
            await entries[0].ExtractToFileAsync(path, overwrite: true);
#if NETWASM
            // The entry's read-only mode is not applied: NetWasm's files have none.
            await Assert.That(Convert.ToString((int)File.GetUnixFileMode(path), 8)).IsEqualTo("666");
#endif
            // A directory entry extracts as a directory.
            entries[1].ExtractToFile(Path.Combine(root, "dir"), overwrite: false);
            await Assert.That(Directory.Exists(Path.Combine(root, "dir"))).IsTrue();
            await Assert.That(() => entries[0].ExtractToFile(Path.Combine(root, "no", "such", "dir.txt"), overwrite: false))
                .Throws<IOException>();
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    // A directory whose mode forbids writing is still created, and its contents extracted into it.
    [Test]
    public async Task ReadOnlyDirectoryEntriesStillExtract()
    {
        var root = NewDirectory();
        try
        {
            var archive = new MemoryStream();
            using (var writer = new TarWriter(archive, leaveOpen: true))
            {
                writer.WriteEntry(new PaxTarEntry(TarEntryType.Directory, "locked/") { Mode = UnixFileMode.UserRead | UnixFileMode.UserExecute });
                writer.WriteEntry(new PaxTarEntry(TarEntryType.RegularFile, "locked/inside.txt") { DataStream = new MemoryStream([7]) });
            }

            archive.Position = 0;
            var target = Path.Combine(root, "target");
            Directory.CreateDirectory(target);
            TarFile.ExtractToDirectory(archive, target, overwriteFiles: false);
            await Assert.That(File.ReadAllBytes(Path.Combine(target, "locked", "inside.txt"))).IsEquivalentTo(new byte[] { 7 });
#if !NETWASM
            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(Path.Combine(target, "locked"), UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            }
#endif
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    // Entries may not leave the destination, by their name or a link's target.
    [Test]
    public async Task EntriesOutsideTheDestinationAreRejected()
    {
        var root = NewDirectory();
        try
        {
            foreach (var (type, name, link) in new[]
            {
                (TarEntryType.RegularFile, "../escape.txt", string.Empty),
                (TarEntryType.SymbolicLink, "link", "../../outside"),
                (TarEntryType.HardLink, "hard", "../outside.txt"),
            })
            {
                var archive = new MemoryStream();
                using (var writer = new TarWriter(archive, leaveOpen: true))
                {
                    var entry = new PaxTarEntry(type, name);
                    if (link.Length > 0)
                    {
                        entry.LinkName = link;
                    }

                    writer.WriteEntry(entry);
                }

                archive.Position = 0;
                var target = Path.Combine(root, "target-" + type);
                Directory.CreateDirectory(target);
                await Assert.That(() => TarFile.ExtractToDirectory(archive, target, overwriteFiles: false)).Throws<IOException>();
            }

            await Assert.That(File.Exists(Path.Combine(root, "escape.txt"))).IsFalse();
            await Assert.That(() => TarFile.ExtractToDirectory(new MemoryStream(), Path.Combine(root, "missing"), false))
                .Throws<DirectoryNotFoundException>();
            await Assert.That(() => TarFile.CreateFromDirectory(Path.Combine(root, "missing"), new MemoryStream(), false))
                .Throws<DirectoryNotFoundException>();
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    // A hard link copied as contents works everywhere; kept as a link it needs hard links, which NetWasm lacks.
    [Test]
    public async Task HardLinksExtractAsCopiesOrThrow()
    {
        var root = NewDirectory();
        try
        {
            var archive = new MemoryStream();
            using (var writer = new TarWriter(archive, leaveOpen: true))
            {
                writer.WriteEntry(new PaxTarEntry(TarEntryType.RegularFile, "original.txt") { DataStream = new MemoryStream(Encoding.ASCII.GetBytes("shared")) });
                writer.WriteEntry(new PaxTarEntry(TarEntryType.HardLink, "alias.txt") { LinkName = "original.txt" });
            }

            var copies = Path.Combine(root, "copies");
            Directory.CreateDirectory(copies);
            archive.Position = 0;
            TarFile.ExtractToDirectory(archive, copies, new TarExtractOptions { HardLinkMode = TarHardLinkMode.CopyContents });
            await Assert.That(File.ReadAllText(Path.Combine(copies, "alias.txt"))).IsEqualTo("shared");

            var links = Path.Combine(root, "links");
            Directory.CreateDirectory(links);
            archive.Position = 0;
            if (Port)
            {
                var exception = Assert.Throws<PlatformNotSupportedException>(() => TarFile.ExtractToDirectory(archive, links, overwriteFiles: false));
                // NetWasm's Release builds use resource keys for messages (UseSystemResourceKeys).
                var keys = AppContext.TryGetSwitch("System.Resources.UseSystemResourceKeys", out var useKeys) && useKeys;
                await Assert.That(exception.Message).Contains(keys ? "NetWasm_HardLinks_NotSupported" : "TarHardLinkMode.CopyContents");
                archive.Position = 0;
                await Assert.That(async () => await TarFile.ExtractToDirectoryAsync(archive, Path.Combine(root, "links"), overwriteFiles: true))
                    .Throws<PlatformNotSupportedException>();
            }
            else
            {
                TarFile.ExtractToDirectory(archive, links, overwriteFiles: false);
                await Assert.That(File.ReadAllText(Path.Combine(links, "alias.txt"))).IsEqualTo("shared");
            }

            await Assert.That(File.ReadAllText(Path.Combine(links, "original.txt"))).IsEqualTo("shared");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    // Devices and FIFOs: NetWasm throws what .NET throws on Windows. (Desktop Linux would need root for devices.)
    [Test]
    public async Task DevicesAndFifosAreNotSupported()
    {
        var root = NewDirectory();
        try
        {
            foreach (var type in new[] { TarEntryType.BlockDevice, TarEntryType.CharacterDevice, TarEntryType.Fifo })
            {
                var entry = new PaxTarEntry(type, "special");
                if (Port || OperatingSystem.IsWindows())
                {
                    var path = Path.Combine(root, type.ToString());
                    var exception = Assert.Throws<InvalidOperationException>(() => entry.ExtractToFile(path, overwrite: false));
                    await Assert.That(exception.Message).Contains(type == TarEntryType.Fifo ? "Fifo" : "device", StringComparison.OrdinalIgnoreCase);
                    await Assert.That(File.Exists(path)).IsFalse();
                }
            }
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    // Symbolic links on disk are archived as links, and links in an archive are created. (Windows needs a privilege
    // to create them, so the desktop lane there skips this.)
    [Test]
    public async Task SymbolicLinksRoundTrip()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var root = NewDirectory();
        try
        {
            var source = Tree(root);
            File.CreateSymbolicLink(Path.Combine(source, "to-a"), "a.txt");
            Directory.CreateSymbolicLink(Path.Combine(source, "to-sub"), "sub");

            var archive = new MemoryStream();
            TarFile.CreateFromDirectory(source, archive, includeBaseDirectory: false);
            var entries = Entries(archive);
            var toA = entries.Single(entry => entry.Name == "to-a");
            await Assert.That(toA.EntryType).IsEqualTo(TarEntryType.SymbolicLink);
            await Assert.That(toA.LinkName).IsEqualTo("a.txt");
            await Assert.That(Convert.ToString((int)toA.Mode, 8)).IsEqualTo("777");
            await Assert.That(entries.Single(entry => entry.Name == "to-sub").EntryType).IsEqualTo(TarEntryType.SymbolicLink);

            var target = Path.Combine(root, "target");
            Directory.CreateDirectory(target);
            TarFile.ExtractToDirectory(archive, target, overwriteFiles: false);
            await Assert.That(new FileInfo(Path.Combine(target, "to-a")).LinkTarget).IsEqualTo("a.txt");
            await Assert.That(File.ReadAllText(Path.Combine(target, "to-a"))).IsEqualTo("alpha");
            await Assert.That(new DirectoryInfo(Path.Combine(target, "to-sub")).LinkTarget).IsEqualTo("sub");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
