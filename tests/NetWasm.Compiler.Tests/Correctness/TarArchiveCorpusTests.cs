// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness;

// The library's own tests (tests/libraries/System.Formats.Tar.Tests) run as wasm32 components. These run the archive
// reader and writer over streams on both targets.
public sealed class TarArchiveCorpusTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void ArchivesMatchDesktopAcrossTargets() =>
        runner.Run(new(
            "TarArchiveCorpus",
            "NetWasm.Correctness.TarArchive",
            """
            using System;
            using System.Collections.Generic;
            using System.Formats.Tar;
            using System.IO;

            namespace NetWasm.Correctness.TarArchive;

            public static class EntryPoint
            {
                private static readonly DateTimeOffset Stamp = new(2024, 5, 6, 7, 8, 9, TimeSpan.Zero);

                public static int Run(int input) => input switch
                {
                    0 => RoundTrip(TarEntryFormat.V7, "folder/file.txt", 700),
                    1 => RoundTrip(TarEntryFormat.Ustar, "folder/file.txt", 512),
                    2 => RoundTrip(TarEntryFormat.Pax, "folder/file.txt", 1),
                    3 => RoundTrip(TarEntryFormat.Gnu, "folder/file.txt", 0),
                    4 => RoundTrip(TarEntryFormat.Pax, new string('p', 300) + "/é.txt", 5_000),
                    5 => RoundTrip(TarEntryFormat.Gnu, new string('g', 300) + "/file.txt", 5_000),
                    6 => Attributes(),
                    7 => Damaged(corrupt: true),
                    8 => Damaged(corrupt: false),
                    _ => Links(),
                };

                private static TarEntry New(TarEntryFormat format, TarEntryType type, string name)
                {
                    TarEntry entry = format switch
                    {
                        TarEntryFormat.V7 => new V7TarEntry(type == TarEntryType.RegularFile ? TarEntryType.V7RegularFile : type, name),
                        TarEntryFormat.Ustar => new UstarTarEntry(type, name),
                        TarEntryFormat.Pax => new PaxTarEntry(type, name),
                        _ => new GnuTarEntry(type, name) { AccessTime = Stamp, ChangeTime = Stamp },
                    };
                    entry.ModificationTime = Stamp;
                    entry.Mode = UnixFileMode.UserRead | UnixFileMode.GroupRead;
                    entry.Uid = 1000;
                    entry.Gid = 100;
                    return entry;
                }

                private static byte[] Archive(TarEntryFormat format, string name, int length)
                {
                    var data = new byte[length];
                    for (var index = 0; index < length; index++) data[index] = (byte)(index * 7);
                    using var stream = new MemoryStream();
                    using (var writer = new TarWriter(stream, format, leaveOpen: true))
                    {
                        var entry = New(format, TarEntryType.RegularFile, name);
                        entry.DataStream = new MemoryStream(data);
                        writer.WriteEntry(entry);
                        writer.WriteEntry(New(format, TarEntryType.Directory, "last/"));
                    }
                    return stream.ToArray();
                }

                // Everything a reader sees, and the archive's bytes unless a pax header carries the writer's process.
                private static int RoundTrip(TarEntryFormat format, string name, int length)
                {
                    var archive = Archive(format, name, length);
                    var hash = new Hash();
                    hash.Add(archive.Length);
                    if (format != TarEntryFormat.Pax) hash.Add(archive);
                    Read(new MemoryStream(archive), copyData: false, ref hash);
                    Read(new MemoryStream(archive), copyData: true, ref hash);
                    return hash.Value;
                }

                private static void Read(Stream stream, bool copyData, ref Hash hash)
                {
                    using var reader = new TarReader(stream);
                    while (reader.GetNextEntry(copyData) is { } entry)
                    {
                        hash.Add((int)entry.Format);
                        hash.Add((int)entry.EntryType);
                        hash.Add(entry.Name);
                        hash.Add(entry.LinkName);
                        hash.Add((int)entry.Mode);
                        hash.Add(entry.Uid);
                        hash.Add(entry.Gid);
                        hash.Add(entry.Checksum == 0 ? 0 : 1);
                        hash.Add(entry.ModificationTime.ToUnixTimeSeconds());
                        hash.Add(entry.Length);
                        if (entry.DataStream is { } data)
                        {
                            using var copy = new MemoryStream();
                            data.CopyTo(copy);
                            hash.Add(copy.ToArray());
                        }
                    }
                }

                private static int Attributes()
                {
                    using var stream = new MemoryStream();
                    using (var writer = new TarWriter(stream, TarEntryFormat.Pax, leaveOpen: true))
                    {
                        writer.WriteEntry(new PaxGlobalExtendedAttributesTarEntry(new Dictionary<string, string> { ["shared"] = "all" }));
                        writer.WriteEntry(new PaxTarEntry(TarEntryType.RegularFile, "file", new Dictionary<string, string> { ["note"] = "één=1", ["empty"] = "" })
                        {
                            ModificationTime = Stamp,
                        });
                    }
                    stream.Position = 0;
                    var hash = new Hash();
                    using var reader = new TarReader(stream);
                    var global = (PaxGlobalExtendedAttributesTarEntry)reader.GetNextEntry()!;
                    hash.Add(global.GlobalExtendedAttributes["shared"]);
                    var file = (PaxTarEntry)reader.GetNextEntry()!;
                    hash.Add(file.ExtendedAttributes["note"]);
                    hash.Add(file.ExtendedAttributes.TryGetValue("empty", out var empty) ? empty : "none");
                    hash.Add(reader.GetNextEntry() is null ? 1 : 0);
                    return hash.Value;
                }

                private static int Damaged(bool corrupt)
                {
                    var archive = Archive(TarEntryFormat.Ustar, "file", 600);
                    if (corrupt) archive[0] ^= 0x55;
                    else Array.Resize(ref archive, 700);
                    try
                    {
                        var hash = new Hash();
                        Read(new MemoryStream(archive), copyData: true, ref hash);
                        return 1;
                    }
                    catch (InvalidDataException) { return 2; }
                    catch (EndOfStreamException) { return 3; }
                }

                private static int Links()
                {
                    var hash = new Hash();
                    foreach (var format in new[] { TarEntryFormat.V7, TarEntryFormat.Ustar, TarEntryFormat.Pax, TarEntryFormat.Gnu })
                    {
                        using var stream = new MemoryStream();
                        using (var writer = new TarWriter(stream, format, leaveOpen: true))
                        {
                            foreach (var type in new[] { TarEntryType.SymbolicLink, TarEntryType.HardLink })
                            {
                                var link = New(format, type, "link");
                                link.LinkName = "target";
                                writer.WriteEntry(link);
                            }
                        }
                        stream.Position = 0;
                        Read(stream, copyData: false, ref hash);
                    }
                    return hash.Value;
                }

                private struct Hash
                {
                    private uint _value;

                    public readonly int Value => (int)(_value & 0x7fffffff);

                    public void Add(long value) => _value = (_value ^ (uint)value ^ (uint)(value >> 32)) * 16777619;

                    public void Add(byte[] bytes)
                    {
                        foreach (var value in bytes) Add(value);
                    }

                    public void Add(string text)
                    {
                        foreach (var value in text) Add(value);
                        Add(text.Length);
                    }
                }

                public static int Trace() => 0;
            }
            """,
            [0, 1, 2, 3, 4, 5, 6, 7, 8, 9])
        {
            PlatformWorld = true,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
        });
}
