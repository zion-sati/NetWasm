// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices.TimeZones
{
    internal sealed class TimeZoneAsset
    {
        internal TimeZoneAsset(
            string dataVersion,
            string identity,
            TimeZoneAssetEntry[] zones,
            TimeZoneAssetEntry? zoneTable,
            ITimeZoneAssetFile file)
        {
            DataVersion = dataVersion ?? throw new ArgumentNullException();
            Identity = identity ?? throw new ArgumentNullException();
            Zones = zones ?? throw new ArgumentNullException();
            ZoneTable = zoneTable;
            File = file ?? throw new ArgumentNullException();
        }

        internal string DataVersion { get; }

        internal string Identity { get; }

        // The zones' TZif files, ordered by name.
        internal TimeZoneAssetEntry[] Zones { get; }

        // zone.tab: the canonical geographic zones, one per line in its third column.
        internal TimeZoneAssetEntry? ZoneTable { get; }

        internal ITimeZoneAssetFile File { get; }

        // Whether the asset has a zone of exactly this name (its zones are in ordinal order).
        internal bool Contains(string name)
        {
            var low = 0;
            var high = Zones.Length - 1;
            while (low <= high)
            {
                var middle = low + (high - low) / 2;
                var comparison = string.CompareOrdinal(Zones[middle].Name, name);
                if (comparison == 0)
                {
                    return true;
                }
                if (comparison < 0)
                {
                    low = middle + 1;
                }
                else
                {
                    high = middle - 1;
                }
            }
            return false;
        }

        // Whether the name is a directory of the zoneinfo tree the asset embeds: a zone's name starts with it and a
        // '/' (its own, when it ends with one).
        internal bool ContainsDirectory(string name)
        {
            var prefix = name.Length != 0 && name[name.Length - 1] == '/' ? name : name + "/";
            var low = 0;
            var high = Zones.Length;
            while (low < high)
            {
                var middle = low + (high - low) / 2;
                if (string.CompareOrdinal(Zones[middle].Name, prefix) < 0)
                {
                    low = middle + 1;
                }
                else
                {
                    high = middle;
                }
            }
            return low < Zones.Length && Zones[low].Name.StartsWith(prefix, StringComparison.Ordinal);
        }

        internal byte[] ReadPayload(TimeZoneAssetEntry entry)
        {
            if (entry == null)
            {
                throw new ArgumentNullException();
            }
            var payload = File.Read(entry.PayloadOffset, entry.PayloadLength);
            if (payload.Length != entry.PayloadLength)
            {
                throw TimeZoneAssetCursor.Invalid("'" + entry.Name + "' is truncated");
            }
            return payload;
        }
    }
}
