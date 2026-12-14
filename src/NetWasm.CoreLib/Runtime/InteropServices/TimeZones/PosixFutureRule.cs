// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices.TimeZones
{
    // A TZif footer's POSIX TZ rule with daylight saving time ("AEST-10AEDT,M10.1.0,M4.1.0/3"): the offsets (east of
    // UTC, unlike POSIX's sign) and the yearly transitions that continue the zone after its last TZif transition. A
    // footer without daylight saving time has no rule: the last transition's offset stays.
    internal sealed class PosixFutureRule
    {
        internal PosixFutureRule(
            int standardOffsetSeconds,
            int daylightOffsetSeconds,
            PosixTransitionRule start,
            PosixTransitionRule end)
        {
            StandardOffsetSeconds = standardOffsetSeconds;
            DaylightOffsetSeconds = daylightOffsetSeconds;
            Start = start;
            End = end;
        }

        internal int StandardOffsetSeconds { get; }

        internal int DaylightOffsetSeconds { get; }

        // Daylight saving time starts here, in standard time.
        internal PosixTransitionRule Start { get; }

        // Daylight saving time ends here, in daylight time.
        internal PosixTransitionRule End { get; }

        internal TimeZoneTransition StartIn(int year) =>
            new(Start.ToUnixSeconds(year, StandardOffsetSeconds), DaylightOffsetSeconds, true, StandardOffsetSeconds);

        internal TimeZoneTransition EndIn(int year) =>
            new(End.ToUnixSeconds(year, DaylightOffsetSeconds), StandardOffsetSeconds, false);

        // Parses a footer; null when it has no daylight saving time. Fails with reason when it is not a POSIX TZ rule.
        internal static PosixFutureRule? Parse(string footer)
        {
            if (footer == null)
            {
                throw new ArgumentNullException();
            }
            var offset = 0;
            SkipName(footer, ref offset);
            var standard = -ReadClock(footer, ref offset, 24);
            if (offset == footer.Length)
            {
                return null;
            }
            SkipName(footer, ref offset);
            var daylight = offset < footer.Length && footer[offset] != ','
                ? -ReadClock(footer, ref offset, 24)
                : standard + 3600;
            Expect(footer, ref offset, ',');
            var start = ReadTransition(footer, ref offset);
            Expect(footer, ref offset, ',');
            var end = ReadTransition(footer, ref offset);
            if (offset != footer.Length)
            {
                throw Invalid();
            }
            return new PosixFutureRule(standard, daylight, start, end);
        }

        // The footer's standard offset, east of UTC, in seconds; fails with reason when the footer does not start with a
        // name and an offset.
        internal static int ParseStandardOffset(string footer)
        {
            if (footer == null)
            {
                throw new ArgumentNullException();
            }
            var offset = 0;
            SkipName(footer, ref offset);
            return -ReadClock(footer, ref offset, 24);
        }

        private static void SkipName(string text, ref int offset)
        {
            if (offset < text.Length && text[offset] == '<')
            {
                var close = text.IndexOf('>', offset + 1);
                if (close <= offset + 1)
                {
                    throw Invalid();
                }
                offset = close + 1;
                return;
            }
            var start = offset;
            while (offset < text.Length && (uint)((text[offset] | 0x20) - 'a') <= 'z' - 'a')
            {
                offset++;
            }
            if (offset - start < 3)
            {
                throw Invalid();
            }
        }

        private static PosixTransitionRule ReadTransition(string text, ref int offset)
        {
            PosixTransitionDateKind kind;
            int month = 0, week = 0, dayOfWeek = 0, day = 0;
            if (offset < text.Length && text[offset] == 'M')
            {
                offset++;
                kind = PosixTransitionDateKind.MonthWeekDay;
                month = ReadNumber(text, ref offset, 1, 12);
                Expect(text, ref offset, '.');
                week = ReadNumber(text, ref offset, 1, 5);
                Expect(text, ref offset, '.');
                dayOfWeek = ReadNumber(text, ref offset, 0, 6);
            }
            else if (offset < text.Length && text[offset] == 'J')
            {
                offset++;
                kind = PosixTransitionDateKind.JulianNoLeapDay;
                day = ReadNumber(text, ref offset, 1, 365);
            }
            else
            {
                kind = PosixTransitionDateKind.ZeroBasedDayOfYear;
                day = ReadNumber(text, ref offset, 0, 365);
            }
            var time = 2 * 3600;
            if (offset < text.Length && text[offset] == '/')
            {
                offset++;
                time = ReadClock(text, ref offset, 167);
            }
            return new PosixTransitionRule(kind, month, week, dayOfWeek, day, time);
        }

        // [+|-]hh[:mm[:ss]] in seconds.
        private static int ReadClock(string text, ref int offset, int maximumHours)
        {
            var sign = 1;
            if (offset < text.Length && text[offset] is '+' or '-')
            {
                sign = text[offset++] == '-' ? -1 : 1;
            }
            var seconds = ReadNumber(text, ref offset, 0, maximumHours) * 3600;
            if (offset < text.Length && text[offset] == ':')
            {
                offset++;
                seconds += ReadNumber(text, ref offset, 0, 59) * 60;
                if (offset < text.Length && text[offset] == ':')
                {
                    offset++;
                    seconds += ReadNumber(text, ref offset, 0, 59);
                }
            }
            return sign * seconds;
        }

        private static int ReadNumber(string text, ref int offset, int minimum, int maximum)
        {
            var start = offset;
            var value = 0;
            while (offset < text.Length && (uint)(text[offset] - '0') <= 9 && offset - start < 4)
            {
                value = value * 10 + (text[offset++] - '0');
            }
            if (offset == start || value < minimum || value > maximum)
            {
                throw Invalid();
            }
            return value;
        }

        private static void Expect(string text, ref int offset, char expected)
        {
            if (offset == text.Length || text[offset] != expected)
            {
                throw Invalid();
            }
            offset++;
        }

        private static TimeZoneAssetValidationException Invalid() =>
            TimeZoneAssetCursor.Invalid("TZif footer is not a POSIX TZ rule");
    }
}
