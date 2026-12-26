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

// System.Formats.Tar on streams: no file system, the same managed code on every platform. Every expected value is
// desktop .NET 11's, which the desktop lane checks against .NET's own System.Formats.Tar; with COVERAGE defined, the
// tests run against the port's source on desktop instead.
public sealed class TarStreamTests
{
    // Test arguments name the format as a string: the generated test catalog would otherwise name .NET's own
    // TarEntryFormat, which the COVERAGE build does not use.
    internal static TarEntryFormat ParseFormat(string name) => name switch
    {
        "V7" => TarEntryFormat.V7,
        "Ustar" => TarEntryFormat.Ustar,
        "Pax" => TarEntryFormat.Pax,
        _ => TarEntryFormat.Gnu,
    };

    private static readonly DateTimeOffset Stamp = new(2024, 5, 6, 7, 8, 9, TimeSpan.Zero);

    private static TarEntry NewEntry(TarEntryFormat format, TarEntryType type, string name) => format switch
    {
        TarEntryFormat.V7 => new V7TarEntry(type, name),
        TarEntryFormat.Ustar => new UstarTarEntry(type, name),
        TarEntryFormat.Pax => new PaxTarEntry(type, name),
        _ => new GnuTarEntry(type, name),
    };

    private static TarEntryType RegularFile(TarEntryFormat format) =>
        format == TarEntryFormat.V7 ? TarEntryType.V7RegularFile : TarEntryType.RegularFile;

    private static TarEntry Stamped(TarEntry entry, UnixFileMode mode)
    {
        entry.ModificationTime = Stamp;
        entry.Mode = mode;
        entry.Uid = 1000;
        entry.Gid = 100;
        if (entry is PosixTarEntry posix)
        {
            posix.UserName = "alice";
            posix.GroupName = "staff";
        }

        return entry;
    }

    // FNV-1a over the archive's bytes, so a test can compare whole archives with desktop .NET's.
    private static string Fingerprint(byte[] bytes)
    {
        unchecked
        {
            var hash = 0xcbf29ce484222325UL;
            foreach (var value in bytes)
            {
                hash = (hash ^ value) * 0x100000001b3UL;
            }

            return bytes.Length + ":" + hash.ToString("x16");
        }
    }

    private static byte[] WriteArchive(TarEntryFormat format, Action<TarWriter, TarEntryFormat> write)
    {
        var buffer = new MemoryStream();
        using (var writer = new TarWriter(buffer, format, leaveOpen: true))
        {
            write(writer, format);
        }

        return buffer.ToArray();
    }

    private static void WriteEveryType(TarWriter writer, TarEntryFormat format)
    {
        const UnixFileMode FileMode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead;
        const UnixFileMode DirectoryMode = FileMode | UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute;

        writer.WriteEntry(Stamped(NewEntry(format, TarEntryType.Directory, "dir/"), DirectoryMode));
        var file = Stamped(NewEntry(format, RegularFile(format), "dir/file.txt"), FileMode);
        file.DataStream = new MemoryStream(Encoding.UTF8.GetBytes("contents of a file"));
        writer.WriteEntry(file);
        var symlink = Stamped(NewEntry(format, TarEntryType.SymbolicLink, "dir/link"), DirectoryMode);
        symlink.LinkName = "file.txt";
        writer.WriteEntry(symlink);
        var hardLink = Stamped(NewEntry(format, TarEntryType.HardLink, "dir/hard"), FileMode);
        hardLink.LinkName = "dir/file.txt";
        writer.WriteEntry(hardLink);
        if (format != TarEntryFormat.V7)
        {
            var block = (PosixTarEntry)Stamped(NewEntry(format, TarEntryType.BlockDevice, "dev/block"), FileMode);
            block.DeviceMajor = 8;
            block.DeviceMinor = 1;
            writer.WriteEntry(block);
            var character = (PosixTarEntry)Stamped(NewEntry(format, TarEntryType.CharacterDevice, "dev/char"), FileMode);
            character.DeviceMajor = 4;
            character.DeviceMinor = 64;
            writer.WriteEntry(character);
            writer.WriteEntry(Stamped(NewEntry(format, TarEntryType.Fifo, "dev/fifo"), FileMode));
        }
    }

    private static string Describe(TarEntry entry)
    {
        var text = new StringBuilder();
        text.Append(entry.Format).Append(' ').Append(entry.EntryType).Append(' ').Append(entry.Name)
            .Append(" mode=").Append(Convert.ToString((int)entry.Mode, 8))
            .Append(" uid=").Append(entry.Uid).Append(" gid=").Append(entry.Gid)
            .Append(" mtime=").Append(entry.ModificationTime.ToUnixTimeSeconds())
            .Append(" len=").Append(entry.Length);
        if (entry.LinkName.Length > 0)
        {
            text.Append(" link=").Append(entry.LinkName);
        }

        if (entry is PosixTarEntry posix)
        {
            text.Append(" user=").Append(posix.UserName).Append(" group=").Append(posix.GroupName);
            if (entry.EntryType is TarEntryType.BlockDevice or TarEntryType.CharacterDevice)
            {
                text.Append(" dev=").Append(posix.DeviceMajor).Append(',').Append(posix.DeviceMinor);
            }
        }

        if (entry.DataStream is { } data)
        {
            using var reader = new StreamReader(data, Encoding.UTF8, false, 1024, leaveOpen: true);
            text.Append(" data=").Append(reader.ReadToEnd());
        }

        return text.ToString();
    }

    private static List<string> ReadAll(byte[] archive, bool copyData = false)
    {
        var lines = new List<string>();
        using var reader = new TarReader(new MemoryStream(archive));
        while (reader.GetNextEntry(copyData) is { } entry)
        {
            lines.Add(Describe(entry));
        }

        return lines;
    }

    [Test]
    [Arguments("V7")]
    [Arguments("Ustar")]
    [Arguments("Pax")]
    [Arguments("Gnu")]
    public async Task EveryEntryTypeRoundTrips(string formatName)
    {
        var format = ParseFormat(formatName);
        var archive = WriteArchive(format, WriteEveryType);
        var lines = ReadAll(archive);

        var user = format == TarEntryFormat.V7 ? string.Empty : " user=alice group=staff";
        var expected = new List<string>
        {
            $"{format} Directory dir/ mode=755 uid=1000 gid=100 mtime=1714979289 len=0{user}",
            $"{format} {RegularFile(format)} dir/file.txt mode=644 uid=1000 gid=100 mtime=1714979289 len=18{user} data=contents of a file",
            $"{format} SymbolicLink dir/link mode=755 uid=1000 gid=100 mtime=1714979289 len=0 link=file.txt{user}",
            $"{format} HardLink dir/hard mode=644 uid=1000 gid=100 mtime=1714979289 len=0 link=dir/file.txt{user}",
        };
        if (format != TarEntryFormat.V7)
        {
            expected.Add($"{format} BlockDevice dev/block mode=644 uid=1000 gid=100 mtime=1714979289 len=0{user} dev=8,1");
            expected.Add($"{format} CharacterDevice dev/char mode=644 uid=1000 gid=100 mtime=1714979289 len=0{user} dev=4,64");
            expected.Add($"{format} Fifo dev/fifo mode=644 uid=1000 gid=100 mtime=1714979289 len=0{user}");
        }

        await Assert.That(string.Join("\n", lines)).IsEqualTo(string.Join("\n", expected));
        await Assert.That(archive.Length % 512).IsEqualTo(0);
    }

    // The bytes themselves, compared with what desktop .NET 11 writes. (PAX is left out: its extended headers' names
    // carry the writer's process ID.)
    [Test]
    [Arguments("V7", "3584:3100d42824c7e009")]
    [Arguments("Ustar", "5120:42220655f14ec3dc")]
    [Arguments("Gnu", "5120:9ac75f5b82f037f9")]
    public async Task ArchiveBytesMatchDesktop(string formatName, string fingerprint)
    {
        var format = ParseFormat(formatName);
        var archive = WriteArchive(format, WriteEveryType);
        await Assert.That(Fingerprint(archive)).IsEqualTo(fingerprint);
    }

    [Test]
    [Arguments("V7")]
    [Arguments("Ustar")]
    [Arguments("Pax")]
    [Arguments("Gnu")]
    public async Task AsyncWriteAndReadMatchSync(string formatName)
    {
        var format = ParseFormat(formatName);
        var buffer = new MemoryStream();
        await using (var writer = new TarWriter(buffer, format, leaveOpen: true))
        {
            var file = NewEntry(format, RegularFile(format), "a.txt");
            file.ModificationTime = Stamp;
            file.DataStream = new MemoryStream(Encoding.UTF8.GetBytes("async data"));
            await writer.WriteEntryAsync(file);
            var directory = NewEntry(format, TarEntryType.Directory, "d/");
            directory.ModificationTime = Stamp;
            await writer.WriteEntryAsync(directory);
        }

        var syncBytes = WriteArchive(format, (writer, f) =>
        {
            var file = NewEntry(f, RegularFile(f), "a.txt");
            file.ModificationTime = Stamp;
            file.DataStream = new MemoryStream(Encoding.UTF8.GetBytes("async data"));
            writer.WriteEntry(file);
            var directory = NewEntry(f, TarEntryType.Directory, "d/");
            directory.ModificationTime = Stamp;
            writer.WriteEntry(directory);
        });

        await Assert.That(Convert.ToHexString(buffer.ToArray())).IsEqualTo(Convert.ToHexString(syncBytes));

        buffer.Position = 0;
        var names = new List<string>();
        await using (var reader = new TarReader(buffer))
        {
            while (await reader.GetNextEntryAsync(copyData: true) is { } entry)
            {
                var text = entry.DataStream is null ? string.Empty : await new StreamReader(entry.DataStream).ReadToEndAsync();
                names.Add(entry.Name + "=" + text);
            }
        }

        await Assert.That(string.Join("|", names)).IsEqualTo("a.txt=async data|d/=");
    }

    // A name over 100 bytes: GNU writes a LongPath entry, PAX a path attribute, Ustar splits it into prefix and name,
    // and V7 cannot hold it.
    [Test]
    public async Task LongNamesUseEachFormatsMechanism()
    {
        var directory = string.Join("/", Enumerable.Repeat("directory", 12));
        var name = directory + "/file.txt";
        var target = directory + "/target-of-the-link.txt";

        foreach (var format in new[] { TarEntryFormat.Ustar, TarEntryFormat.Pax, TarEntryFormat.Gnu })
        {
            var archive = WriteArchive(format, (writer, f) =>
            {
                var file = NewEntry(f, TarEntryType.RegularFile, name);
                file.DataStream = new MemoryStream([1, 2, 3]);
                writer.WriteEntry(file);
                if (f != TarEntryFormat.Ustar)
                {
                    var link = NewEntry(f, TarEntryType.SymbolicLink, "link");
                    link.LinkName = target;
                    writer.WriteEntry(link);
                }
            });

            using var reader = new TarReader(new MemoryStream(archive));
            var first = reader.GetNextEntry()!;
            await Assert.That(first.Name).IsEqualTo(name);
            await Assert.That(first.Length).IsEqualTo(3L);
            if (format != TarEntryFormat.Ustar)
            {
                await Assert.That(reader.GetNextEntry()!.LinkName).IsEqualTo(target);
            }

            await Assert.That(reader.GetNextEntry()).IsNull();
        }

        var v7 = new MemoryStream();
        using var v7Writer = new TarWriter(v7, TarEntryFormat.V7);
        var tooLong = new V7TarEntry(TarEntryType.V7RegularFile, name);
        await Assert.That(() => v7Writer.WriteEntry(tooLong)).Throws<ArgumentException>();
    }

    [Test]
    public async Task PaxExtendedAndGlobalAttributesRoundTrip()
    {
        var buffer = new MemoryStream();
        using (var writer = new TarWriter(buffer, leaveOpen: true))
        {
            writer.WriteEntry(new PaxGlobalExtendedAttributesTarEntry(new Dictionary<string, string> { ["comment"] = "global" }));
            var entry = new PaxTarEntry(TarEntryType.RegularFile, "file", new Dictionary<string, string>
            {
                ["custom.key"] = "value",
                ["mtime"] = "1714979289.25",
                ["uname"] = "a user name longer than the thirty-two bytes ustar allows",
            });
            entry.DataStream = new MemoryStream(Encoding.ASCII.GetBytes("x"));
            writer.WriteEntry(entry);
        }

        // The extended headers' own names: "<dir>/GlobalHead.<pid>.1" and "./PaxHeaders.<pid>/file". NetWasm has no
        // process, so its pid is 0.
        var bytes = buffer.ToArray();
        var globalName = Encoding.ASCII.GetString(bytes, 0, 100).TrimEnd('\0');
        var extendedName = Encoding.ASCII.GetString(bytes, 1024, 100).TrimEnd('\0');
        static string WithoutDigits(string text) => new(text.Where(c => !char.IsAsciiDigit(c)).ToArray());
        await Assert.That(WithoutDigits(globalName[globalName.LastIndexOf('/')..])).IsEqualTo("/GlobalHead..");
        await Assert.That(WithoutDigits(extendedName)[..14]).IsEqualTo("./PaxHeaders./");
#if NETWASM || COVERAGE
        await Assert.That(globalName.EndsWith("/GlobalHead.0.1", StringComparison.Ordinal)).IsTrue();
        await Assert.That(extendedName.StartsWith("./PaxHeaders.0/", StringComparison.Ordinal)).IsTrue();
#endif

        buffer.Position = 0;
        using var reader = new TarReader(buffer);
        var global = (PaxGlobalExtendedAttributesTarEntry)reader.GetNextEntry()!;
        await Assert.That(global.EntryType).IsEqualTo(TarEntryType.GlobalExtendedAttributes);
        await Assert.That(global.GlobalExtendedAttributes["comment"]).IsEqualTo("global");

        var file = (PaxTarEntry)reader.GetNextEntry()!;
        await Assert.That(file.ExtendedAttributes["custom.key"]).IsEqualTo("value");
        await Assert.That(file.UserName).IsEqualTo("a user name longer than the thirty-two bytes ustar allows");
        await Assert.That(file.ModificationTime).IsEqualTo(DateTimeOffset.FromUnixTimeMilliseconds(1714979289250));
        await Assert.That(reader.GetNextEntry()).IsNull();
    }

    // Converting an entry keeps what the target format can hold.
    [Test]
    public async Task EntriesConvertBetweenFormats()
    {
        var gnu = new GnuTarEntry(TarEntryType.RegularFile, "converted.txt")
        {
            ModificationTime = Stamp,
            AccessTime = Stamp.AddSeconds(1),
            ChangeTime = Stamp.AddSeconds(2),
            UserName = "bob",
            Mode = UnixFileMode.UserRead,
        };

        var pax = new PaxTarEntry(gnu);
        await Assert.That(pax.Format).IsEqualTo(TarEntryFormat.Pax);
        await Assert.That(pax.UserName).IsEqualTo("bob");
        await Assert.That(pax.Mode).IsEqualTo(UnixFileMode.UserRead);

        var ustar = new UstarTarEntry(pax);
        await Assert.That(ustar.EntryType).IsEqualTo(TarEntryType.RegularFile);
        var v7 = new V7TarEntry(ustar);
        await Assert.That(v7.EntryType).IsEqualTo(TarEntryType.V7RegularFile);
        var back = new GnuTarEntry(v7);
        await Assert.That(back.EntryType).IsEqualTo(TarEntryType.RegularFile);
        await Assert.That(back.Name).IsEqualTo("converted.txt");
        await Assert.That(back.ModificationTime).IsEqualTo(Stamp);

        await Assert.That(() => new V7TarEntry(new PaxGlobalExtendedAttributesTarEntry(new Dictionary<string, string>())))
            .Throws<ArgumentException>();
    }

    // An unseekable archive: data streams are read in order, and copyData keeps them after the reader moves on.
    [Test]
    public async Task UnseekableArchivesReadInOrder()
    {
        var archive = WriteArchive(TarEntryFormat.Ustar, (writer, format) =>
        {
            foreach (var name in new[] { "one", "two" })
            {
                var entry = new UstarTarEntry(TarEntryType.RegularFile, name) { DataStream = new MemoryStream(Encoding.ASCII.GetBytes(name + "!")) };
                writer.WriteEntry(entry);
            }
        });

        using (var reader = new TarReader(new ForwardOnlyStream(archive)))
        {
            var one = reader.GetNextEntry()!;
            await Assert.That(one.DataStream!.CanSeek).IsFalse();
            await Assert.That(new StreamReader(one.DataStream).ReadToEnd()).IsEqualTo("one!");
            var two = reader.GetNextEntry()!;
            await Assert.That(new StreamReader(two.DataStream!).ReadToEnd()).IsEqualTo("two!");
            await Assert.That(reader.GetNextEntry()).IsNull();
        }

        var copied = new List<TarEntry>();
        using (var reader = new TarReader(new ForwardOnlyStream(archive)))
        {
            while (reader.GetNextEntry(copyData: true) is { } entry)
            {
                copied.Add(entry);
            }
        }

        await Assert.That(string.Join(",", copied.Select(entry => new StreamReader(entry.DataStream!).ReadToEnd()))).IsEqualTo("one!,two!");
    }

    [Test]
    public async Task CorruptAndCompressedArchivesAreRejected()
    {
        var archive = WriteArchive(TarEntryFormat.Ustar, (writer, format) =>
            writer.WriteEntry(new UstarTarEntry(TarEntryType.Directory, "d/")));
        archive[148] ^= 0x01; // The checksum field.
        await Assert.That(() => new TarReader(new MemoryStream(archive)).GetNextEntry()).Throws<InvalidDataException>();

        // A gzip stream's first block: its checksum field is not an octal number, which sends the reader to look for
        // compression signatures.
        var gzip = new byte[512];
        gzip[0] = 0x1F;
        gzip[1] = 0x8B;
        gzip[2] = 0x08;
        Encoding.ASCII.GetBytes("zz").CopyTo(gzip, 148);
        var exception = Assert.Throws<InvalidDataException>(() => new TarReader(new MemoryStream(gzip)).GetNextEntry());
        await Assert.That(exception.Message).Contains("GZIP");

        await Assert.That(new TarReader(new MemoryStream(new byte[1024])).GetNextEntry()).IsNull();
        await Assert.That(new TarReader(new MemoryStream()).GetNextEntry()).IsNull();
    }

    [Test]
    public async Task InvalidArgumentsThrow()
    {
        await Assert.That(() => new TarWriter(new MemoryStream(), (TarEntryFormat)42)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => new TarWriter(new ForwardOnlyStream([]))).Throws<ArgumentException>();
        await Assert.That(() => new TarReader(Stream.Null).GetNextEntry()).ThrowsNothing();
        await Assert.That(() => new UstarTarEntry(TarEntryType.SparseFile, "s")).Throws<ArgumentException>();
        await Assert.That(() => new UstarTarEntry(TarEntryType.RegularFile, string.Empty)).Throws<ArgumentException>();
        var directory = new PaxTarEntry(TarEntryType.Directory, "d/");
        await Assert.That(() => directory.DataStream = new MemoryStream()).Throws<InvalidOperationException>();
        var file = new PaxTarEntry(TarEntryType.RegularFile, "f");
        await Assert.That(() => file.LinkName = "x").Throws<InvalidOperationException>();
        await Assert.That(() => file.DeviceMajor = 1).Throws<InvalidOperationException>();
        await Assert.That(() => file.Mode = (UnixFileMode)0x10000).Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => new TarExtractOptions { HardLinkMode = (TarHardLinkMode)9 }).Throws<ArgumentOutOfRangeException>();

        var disposed = new TarWriter(new MemoryStream());
        disposed.Dispose();
        await Assert.That(() => disposed.WriteEntry(file)).Throws<ObjectDisposedException>();
    }

    // GNU's sparse format 1.0 in a PAX entry: a map of data segments at the start of the data, then the segments. The
    // reader expands it to the real file, holes as zeros.
    [Test]
    public async Task PaxSparseEntriesExpand()
    {
        var map = Encoding.ASCII.GetBytes("2\n2\n3\n9\n2\n");
        var data = new byte[512 + 5];
        map.CopyTo(data, 0);
        Encoding.ASCII.GetBytes("abcde").CopyTo(data, 512);

        var buffer = new MemoryStream();
        using (var writer = new TarWriter(buffer, leaveOpen: true))
        {
            var entry = new PaxTarEntry(TarEntryType.RegularFile, "GNUSparseFile.0/sparse.bin", new Dictionary<string, string>
            {
                ["GNU.sparse.major"] = "1",
                ["GNU.sparse.minor"] = "0",
                ["GNU.sparse.name"] = "sparse.bin",
                ["GNU.sparse.realsize"] = "12",
            });
            entry.DataStream = new MemoryStream(data);
            writer.WriteEntry(entry);
        }

        buffer.Position = 0;
        using (var reader = new TarReader(buffer, leaveOpen: true))
        {
            var entry = reader.GetNextEntry()!;
            await Assert.That(entry.Name).IsEqualTo("sparse.bin");
            await Assert.That(entry.Length).IsEqualTo(12L);
            var expanded = new MemoryStream();
            entry.DataStream!.CopyTo(expanded);
            await Assert.That(Convert.ToHexString(expanded.ToArray())).IsEqualTo("000061626300000000646500");
        }

        buffer.Position = 0;
        await using (var reader = new TarReader(buffer, leaveOpen: true))
        {
            var entry = (await reader.GetNextEntryAsync(copyData: true))!;
            var bytes = new byte[12];
            var read = 0;
            while (read < bytes.Length)
            {
                var count = await entry.DataStream!.ReadAsync(bytes.AsMemory(read));
                if (count == 0)
                {
                    break;
                }

                read += count;
            }

            await Assert.That(Convert.ToHexString(bytes)).IsEqualTo("000061626300000000646500");
        }

        // Extracted to a file, the holes are written as zeros (or left as holes where the file system has them).
        buffer.Position = 0;
        var directory = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "netwasm-tar-sparse-" + Guid.NewGuid().ToString("N"))).FullName;
        var path = Path.Combine(directory, "sparse.bin");
        try
        {
            using (var reader = new TarReader(buffer, leaveOpen: true))
            {
                reader.GetNextEntry()!.ExtractToFile(path, overwrite: false);
            }

            await Assert.That(Convert.ToHexString(File.ReadAllBytes(path))).IsEqualTo("000061626300000000646500");
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    // A map of several 512-byte blocks whose numbers cross each block's end is read whole.
    [Test]
    public async Task APaxSparseMapMayCrossBlockBoundaries()
    {
        const int Segments = 300;
        const int First = 100_000;
        var map = new StringBuilder("300\n");
        for (var segment = 0; segment < Segments; segment++)
        {
            map.Append(First + 2 * segment).Append("\n1\n");
        }
        var mapLength = (map.Length + 511) / 512 * 512;
        var data = new byte[mapLength + Segments];
        Encoding.ASCII.GetBytes(map.ToString()).CopyTo(data, 0);
        data.AsSpan(mapLength).Fill(7);

        var buffer = new MemoryStream();
        using (var writer = new TarWriter(buffer, leaveOpen: true))
        {
            writer.WriteEntry(new PaxTarEntry(TarEntryType.RegularFile, "GNUSparseFile.0/sparse.bin", new Dictionary<string, string>
            {
                ["GNU.sparse.major"] = "1",
                ["GNU.sparse.minor"] = "0",
                ["GNU.sparse.name"] = "sparse.bin",
                ["GNU.sparse.realsize"] = $"{First + 2 * Segments}",
            })
            {
                DataStream = new MemoryStream(data),
            });
        }

        buffer.Position = 0;
        using var reader = new TarReader(buffer);
        var expanded = new MemoryStream();
        reader.GetNextEntry()!.DataStream!.CopyTo(expanded);
        var bytes = expanded.ToArray();
        await Assert.That(bytes.Length).IsEqualTo(First + 2 * Segments);
        await Assert.That(bytes.Count(value => value == 7)).IsEqualTo(Segments);
        await Assert.That(bytes[First]).IsEqualTo((byte)7);
        await Assert.That(bytes[First + 2 * (Segments - 1)]).IsEqualTo((byte)7);
    }

    // A stream that reads forwards and nothing else.
    private sealed class ForwardOnlyStream(byte[] bytes) : Stream
    {
        private readonly MemoryStream _inner = new(bytes);

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => _inner.Read(buffer, offset, count);
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
