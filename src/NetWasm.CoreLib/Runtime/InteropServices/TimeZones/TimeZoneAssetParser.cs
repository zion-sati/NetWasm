// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices.TimeZones
{
    using System.Collections.Generic;

    // Reads the entry index of asset format 2 (an embedded zoneinfo directory): the magic, the IANA version, then
    // name-ordered entries, each a name and its file (a zone's TZif file, or zone.tab), and a SHA-256 of everything
    // before it. Hosts verify the digest before mounting the asset; a zone's file is read when that zone is first used.
    internal sealed class TimeZoneAssetParser : ITimeZoneAssetParser
    {
        private const int DigestLength = 32;
        private const string ZoneTableName = "zone.tab";
        private static readonly byte[] Magic = { 0x4e, 0x57, 0x54, 0x5a, 2, 0, 0, 0 };

        public TimeZoneAsset Parse(ITimeZoneAssetFile file)
        {
            if (file == null)
            {
                throw new ArgumentNullException();
            }
            var cursor = new TimeZoneAssetCursor(file, 0);
            for (var index = 0; index < Magic.Length; index++)
            {
                if (cursor.ReadByte() != Magic[index])
                {
                    throw TimeZoneAssetCursor.Invalid("asset format version is incompatible");
                }
            }
            var dataVersion = cursor.ReadText(cursor.ReadUInt16(), "IANA version");
            if (dataVersion.Length == 0)
            {
                throw TimeZoneAssetCursor.Invalid("IANA version is empty");
            }
            var entryCount = cursor.ReadCount("entry count");
            var zones = new List<TimeZoneAssetEntry>();
            TimeZoneAssetEntry? zoneTable = null;
            string? previous = null;
            for (var entryIndex = 0; entryIndex < entryCount; entryIndex++)
            {
                var name = cursor.ReadText(cursor.ReadUInt16(), "entry name");
                if (name.Length == 0 || name[0] == '/' || name.Contains(".."))
                {
                    throw TimeZoneAssetCursor.Invalid("entry name is not normalized");
                }
                if (previous != null && string.CompareOrdinal(previous, name) >= 0)
                {
                    throw TimeZoneAssetCursor.Invalid("entries are not uniquely ordered by name");
                }
                previous = name;
                var length = cursor.ReadCount("entry length");
                var entry = new TimeZoneAssetEntry(name, cursor.Position, length);
                cursor.Skip(length);
                if (name == ZoneTableName)
                {
                    zoneTable = entry;
                }
                else
                {
                    zones.Add(entry);
                }
            }
            if (zones.Count == 0)
            {
                throw TimeZoneAssetCursor.Invalid("asset contains no zones");
            }
            var digest = file.Read(cursor.Position, DigestLength + 1);
            if (digest.Length < DigestLength)
            {
                throw TimeZoneAssetCursor.Invalid("asset is truncated");
            }
            if (digest.Length > DigestLength)
            {
                throw TimeZoneAssetCursor.Invalid("asset contains trailing payload data");
            }
            return new TimeZoneAsset(dataVersion, ToHex(digest), zones.ToArray(), zoneTable, file);
        }

        private static string ToHex(byte[] bytes)
        {
            const string alphabet = "0123456789abcdef";
            var characters = new char[bytes.Length * 2];
            for (var index = 0; index < bytes.Length; index++)
            {
                characters[index * 2] = alphabet[bytes[index] >> 4];
                characters[index * 2 + 1] = alphabet[bytes[index] & 15];
            }
            return new string(characters);
        }
    }
}
