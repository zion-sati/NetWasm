// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices.TimeZones
{
    // One file of the asset's embedded zoneinfo directory: a zone's TZif file, or zone.tab.
    internal sealed class TimeZoneAssetEntry
    {
        internal TimeZoneAssetEntry(string name, long payloadOffset, int payloadLength)
        {
            Name = name ?? throw new ArgumentNullException();
            if (payloadOffset < 0 || payloadLength < 0)
            {
                throw new ArgumentOutOfRangeException();
            }
            PayloadOffset = payloadOffset;
            PayloadLength = payloadLength;
        }

        internal string Name { get; }

        internal long PayloadOffset { get; }

        internal int PayloadLength { get; }
    }
}
