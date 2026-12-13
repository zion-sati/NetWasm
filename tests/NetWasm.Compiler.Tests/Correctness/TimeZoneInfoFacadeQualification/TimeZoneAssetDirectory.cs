// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Text;

namespace NetWasm.Compiler.Tests.Correctness.TimeZoneInfoFacadeQualification;

// A timezone asset's entries written out as a zoneinfo directory (each zone's TZif file under its IANA name, and
// zone.tab), so desktop .NET reads, through TZDIR, the bytes NetWasm reads from the asset.
internal static class TimeZoneAssetDirectory
{
    private static readonly byte[] Magic = [0x4e, 0x57, 0x54, 0x5a, 2, 0, 0, 0];

    // Writes the entries under the directory and returns their names.
    internal static ImmutableArray<string> Extract(string assetPath, string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(assetPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        using var reader = new BinaryReader(File.OpenRead(assetPath), Encoding.ASCII);
        if (!reader.ReadBytes(Magic.Length).AsSpan().SequenceEqual(Magic))
        {
            throw new InvalidDataException("the timezone asset is not asset format 2");
        }
        reader.ReadBytes(reader.ReadUInt16());
        var count = reader.ReadInt32();
        var names = ImmutableArray.CreateBuilder<string>(count);
        for (var index = 0; index < count; index++)
        {
            var name = Encoding.ASCII.GetString(reader.ReadBytes(reader.ReadUInt16()));
            var path = Path.GetFullPath(Path.Combine(directory, name));
            if (!path.StartsWith(Path.GetFullPath(directory) + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            {
                throw new InvalidDataException($"the timezone asset entry '{name}' is outside the directory");
            }
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, reader.ReadBytes(reader.ReadInt32()));
            names.Add(name);
        }
        return names.MoveToImmutable();
    }
}
