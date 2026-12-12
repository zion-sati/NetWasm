// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices.TimeZones
{
    internal readonly struct TimeZoneTransition
    {
        internal TimeZoneTransition(
            long unixSeconds,
            int offsetSeconds,
            bool isDaylightSavingTime,
            int? standardOffsetSeconds = null)
        {
            UnixSeconds = unixSeconds;
            OffsetSeconds = offsetSeconds;
            IsDaylightSavingTime = isDaylightSavingTime;
            StandardOffsetSeconds = standardOffsetSeconds ?? offsetSeconds;
        }

        internal long UnixSeconds { get; }
        internal int OffsetSeconds { get; }
        internal bool IsDaylightSavingTime { get; }

        // The standard offset of the period the transition starts, which a local time in the gap before it takes.
        internal int StandardOffsetSeconds { get; }
    }
}
