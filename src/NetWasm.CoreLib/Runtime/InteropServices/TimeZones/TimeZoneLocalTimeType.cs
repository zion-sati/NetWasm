// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices.TimeZones
{
    // A TZif local time type (ttinfo): its UTC offset, whether it is daylight saving time, and where its
    // abbreviation starts in the file's abbreviation characters.
    internal readonly struct TimeZoneLocalTimeType
    {
        internal TimeZoneLocalTimeType(int offsetSeconds, bool isDaylightSavingTime, int abbreviationIndex)
        {
            OffsetSeconds = offsetSeconds;
            IsDaylightSavingTime = isDaylightSavingTime;
            AbbreviationIndex = abbreviationIndex;
        }

        internal int OffsetSeconds { get; }

        internal bool IsDaylightSavingTime { get; }

        internal int AbbreviationIndex { get; }
    }
}
