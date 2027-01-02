// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System
{
    internal enum TimeZoneInfoOptions { NoThrowOnInvalidTime }

    // There are no time zones, so the files shared with NetWasm.CoreLib see those of a machine whose local time is UTC.
    internal static class TimeZoneInfo
    {
        internal static TimeSpan GetLocalUtcOffset(DateTime dateTime, TimeZoneInfoOptions flags) => default;
        internal static DateTime ConvertTimeToUtc(DateTime dateTime, TimeZoneInfoOptions flags) => DateTime.SpecifyKind(dateTime, DateTimeKind.Utc);
    }
}
