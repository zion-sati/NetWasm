// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System
{
    using Runtime.InteropServices;
    using Runtime.InteropServices.TimeZones;

    // NetWasm: upstream's DateTime, DateTimeFormat and DateTimeParse read TimeZoneInfo.Local. These read the platform's
    // local-time service instead, the offsets DateTime.Now, ToLocalTime and ToUniversalTime use, so the clock and
    // formatting and parsing a date do not build the time-zone catalog.
    public sealed partial class TimeZoneInfo
    {
        // The local zone's offset for a time: a UTC time's instant, or a local or unspecified time read as local.
        internal static TimeSpan GetLocalUtcOffset(DateTime dateTime, TimeZoneInfoOptions flags)
        {
            var basis = dateTime.Kind == DateTimeKind.Utc
                ? LocalTimeBasis.Utc
                : dateTime.IsAmbiguousDaylightSavingTime()
                    ? LocalTimeBasis.LocalAmbiguousDaylight
                    : LocalTimeBasis.Local;
            return new TimeSpan(PlatformServices.LocalTimeOffsets.Resolve(dateTime.Ticks, basis).Ticks);
        }

        // Upstream's DateTime.Now reads this: the local time at a UTC instant, kept within DateTime's range, and whether it
        // is the daylight half of an ambiguous hour (upstream caches the local zone's next transition for it).
        internal static long GetLocalDateTimeNowTicks(DateTime utcNow, out bool isAmbiguous)
        {
            var localTicks = utcNow.Ticks + GetLocalUtcOffsetFromUtc(utcNow, out isAmbiguous).Ticks;
            return localTicks < DateTime.MinTicks ? DateTime.MinTicks : localTicks > DateTime.MaxTicks ? DateTime.MaxTicks : localTicks;
        }

        // Upstream's DateTime.ToUniversalTime reads this for a local or unspecified time: that time read as local, less
        // the local zone's offset, kept within DateTime's range.
        internal static DateTime ConvertTimeToUtc(DateTime dateTime, TimeZoneInfoOptions flags)
        {
            var utcTicks = dateTime.Ticks - GetLocalUtcOffset(dateTime, flags).Ticks;
            return new DateTime(
                utcTicks < DateTime.MinTicks ? DateTime.MinTicks : utcTicks > DateTime.MaxTicks ? DateTime.MaxTicks : utcTicks,
                DateTimeKind.Utc);
        }

        // Whether a local or unspecified time, read as local, is in the local zone's daylight saving time (upstream's
        // DateTime.IsDaylightSavingTime asks TimeZoneInfo.Local).
        internal static bool IsLocalDaylightSavingTime(DateTime dateTime) =>
            PlatformServices.LocalTimeOffsets.Resolve(
                dateTime.Ticks,
                dateTime.IsAmbiguousDaylightSavingTime() ? LocalTimeBasis.LocalAmbiguousDaylight : LocalTimeBasis.Local)
                .IsDaylightSavingTime;

        // The local zone's offset at a UTC instant, and whether the local time it gives is the daylight half of an
        // ambiguous hour.
        internal static TimeSpan GetLocalUtcOffsetFromUtc(DateTime utcDateTime, out bool isAmbiguousLocalDst)
        {
            var offset = PlatformServices.LocalTimeOffsets.Resolve(utcDateTime.Ticks, LocalTimeBasis.Utc);
            isAmbiguousLocalDst = offset.IsAmbiguousDaylightSavingTime;
            return new TimeSpan(offset.Ticks);
        }
    }
}
