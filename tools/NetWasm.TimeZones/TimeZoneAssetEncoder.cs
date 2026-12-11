// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text;

namespace NetWasm.TimeZones;

// Asset format 2: an embedded zoneinfo directory, as .NET's WASI and browser builds read one. After the magic and the
// IANA version come the entries, ordered by name: each selected zone's TZif file under its IANA name, and zone.tab,
// which lists the canonical zones for TimeZoneInfo.GetSystemTimeZones. A SHA-256 of everything before it ends the asset.
internal sealed class TimeZoneAssetEncoder : ITimeZoneAssetEncoder
{
    private static readonly byte[] Magic = [0x4e, 0x57, 0x54, 0x5a, 2, 0, 0, 0];

    internal const string ZoneTabName = "zone.tab";

    public TimeZoneAssetArtifact Encode(
        string dataVersion,
        ImmutableArray<TimeZoneDefinition> zones)
    {
        ValidateText(dataVersion, "IANA version");
        if (zones.IsDefaultOrEmpty)
        {
            throw new ArgumentException("Timezone asset requires at least one zone.");
        }
        var entries = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);
        string? previousName = null;
        foreach (var zone in zones)
        {
            ArgumentNullException.ThrowIfNull(zone);
            ValidateText(zone.Name, "zone name");
            if (previousName is not null &&
                StringComparer.Ordinal.Compare(previousName, zone.Name) >= 0)
            {
                throw new ArgumentException(
                    "Timezone definitions must be uniquely ordered by name.");
            }
            previousName = zone.Name;
            if (zone.Name == ZoneTabName)
            {
                throw new ArgumentException($"'{ZoneTabName}' is not a timezone name.");
            }
            if (zone.Tzif.IsDefault || zone.Tzif.Length < 4 ||
                zone.Tzif[0] != 'T' || zone.Tzif[1] != 'Z' || zone.Tzif[2] != 'i' || zone.Tzif[3] != 'f')
            {
                throw new ArgumentException($"Timezone '{zone.Name}' is not a TZif file.");
            }
            entries.Add(zone.Name, [.. zone.Tzif]);
        }
        entries.Add(ZoneTabName, EncodeZoneTab(zones));
        using var payload = new MemoryStream();
        using (var writer = new BinaryWriter(payload, Encoding.ASCII, leaveOpen: true))
        {
            writer.Write(Magic);
            WriteText(writer, dataVersion, "IANA version");
            writer.Write(entries.Count);
            foreach (var (name, contents) in entries)
            {
                WriteText(writer, name, "entry name");
                writer.Write(contents.Length);
                writer.Write(contents);
            }
        }
        var bytes = payload.ToArray();
        var digest = SHA256.HashData(bytes);
        return new TimeZoneAssetArtifact(
            [.. bytes, .. digest],
            Convert.ToHexStringLower(digest));
    }

    // zone.tab's layout (territory, coordinates, zone), one line per canonical geographic zone: tzdata's zone.tab
    // leaves out aliases and the Etc and Factory zones, and TimeZoneInfo reads only the zone column.
    private static byte[] EncodeZoneTab(ImmutableArray<TimeZoneDefinition> zones)
    {
        var text = new StringBuilder();
        foreach (var zone in zones)
        {
            if (zone.IsAlias || zone.Name.StartsWith("Etc/", StringComparison.Ordinal) || zone.Name == "Factory" ||
                !zone.Name.Contains('/'))
            {
                continue;
            }
            text.Append("??\t+0000+00000\t").Append(zone.Name).Append('\n');
        }
        return Encoding.ASCII.GetBytes(text.ToString());
    }

    private static void WriteText(BinaryWriter writer, string value, string field)
    {
        ValidateText(value, field);
        var bytes = Encoding.ASCII.GetBytes(value);
        writer.Write(checked((ushort)bytes.Length));
        writer.Write(bytes);
    }

    private static void ValidateText(string value, string field)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (value.Length == 0 || value.Length > ushort.MaxValue ||
            value.Any(character => character is < (char)0x21 or > (char)0x7e))
        {
            throw new ArgumentException($"{field} must be printable ASCII.");
        }
    }
}
