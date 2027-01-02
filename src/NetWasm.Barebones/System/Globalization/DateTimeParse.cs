// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Globalization
{
    // Dates with a time zone's offset, or without one. Local time is UTC, as on a machine set to it.
    internal static class DateTimeParse
    {
        internal static bool TryParse(ReadOnlySpan<char> text, DateTimeStyles styles, out DateTime result)
        {
            Validate(styles);
            var reader = new IsoText(text);
            result = default;
            if (!reader.ReadDateAndTime() || !reader.ReadOffset()) return false;
            long ticks = reader.Ticks - reader.OffsetTicks;
            // .NET takes a time of the first day that its offset moves before that day for a time of it.
            if (ticks < 0) ticks += TimeSpan.TicksPerDay;
            if (ticks > DateTime.MaxTicks) return false;
            result = new DateTime(ticks, KindOf(reader.Offset, styles));
            return true;
        }

        internal static bool TryParse(ReadOnlySpan<char> text, DateTimeStyles styles, out DateTimeOffset result)
        {
            Validate(styles);
            if ((styles & DateTimeStyles.NoCurrentDateDefault) != 0) TrapRuntime.Trap();
            var reader = new IsoText(text);
            result = default;
            if (!reader.ReadDateAndTime() || !reader.ReadOffset()) return false;
            long utcTicks = reader.Ticks - reader.OffsetTicks;
            if ((ulong)utcTicks > DateTime.MaxTicks) return false;
            result = (styles & DateTimeStyles.AdjustToUniversal) != 0
                ? new DateTimeOffset(utcTicks, default)
                : new DateTimeOffset(reader.Ticks, new TimeSpan(reader.OffsetTicks));
            return true;
        }

        private static DateTimeKind KindOf(IsoOffset offset, DateTimeStyles styles)
        {
            if (offset == IsoOffset.None && (styles & (DateTimeStyles.AssumeLocal | DateTimeStyles.AssumeUniversal)) == 0) return DateTimeKind.Unspecified;
            if ((styles & DateTimeStyles.AdjustToUniversal) != 0) return DateTimeKind.Utc;
            return offset == IsoOffset.Utc && (styles & DateTimeStyles.RoundtripKind) != 0 ? DateTimeKind.Utc : DateTimeKind.Local;
        }

        private static void Validate(DateTimeStyles styles)
        {
            const DateTimeStyles Assume = DateTimeStyles.AssumeLocal | DateTimeStyles.AssumeUniversal;
            const DateTimeStyles All = DateTimeStyles.AllowWhiteSpaces | DateTimeStyles.NoCurrentDateDefault | DateTimeStyles.AdjustToUniversal
                | Assume | DateTimeStyles.RoundtripKind;
            if ((styles & ~All) != 0 || (styles & Assume) == Assume
                || (styles & DateTimeStyles.RoundtripKind) != 0 && (styles & (Assume | DateTimeStyles.AdjustToUniversal)) != 0) TrapRuntime.Trap();
        }

        // Of the styles, a date or a time alone takes only those that allow spaces.
        internal static void ValidateWithoutZone(DateTimeStyles style)
        {
            if ((style & ~DateTimeStyles.AllowWhiteSpaces) != 0) TrapRuntime.Trap();
        }
    }
}
