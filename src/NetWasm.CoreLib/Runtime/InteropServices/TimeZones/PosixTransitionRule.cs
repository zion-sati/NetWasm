// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices.TimeZones
{
    internal enum PosixTransitionDateKind
    {
        // Mm.w.d: day d (0 is Sunday) of week w (5 is the last) of month m.
        MonthWeekDay,

        // Jn: day n of the year, 1 to 365, never counting February 29.
        JulianNoLeapDay,

        // n: day n of the year, 0 to 365, counting February 29.
        ZeroBasedDayOfYear,
    }

    // One transition of a POSIX TZ rule: the date and the local time of day (in seconds, -167 to 167 hours) it happens at,
    // in the time in effect before it.
    internal readonly struct PosixTransitionRule
    {
        internal PosixTransitionRule(PosixTransitionDateKind kind, int month, int week, int dayOfWeek, int day, int timeOfDaySeconds)
        {
            Kind = kind;
            Month = month;
            Week = week;
            DayOfWeek = dayOfWeek;
            Day = day;
            TimeOfDaySeconds = timeOfDaySeconds;
        }

        internal PosixTransitionDateKind Kind { get; }

        internal int Month { get; }

        internal int Week { get; }

        internal int DayOfWeek { get; }

        internal int Day { get; }

        internal int TimeOfDaySeconds { get; }

        // The transition's UTC instant in year, as seconds since 1970, given the UTC offset in effect before it.
        internal long ToUnixSeconds(int year, int offsetBeforeSeconds)
        {
            long days;
            if (Kind == PosixTransitionDateKind.MonthWeekDay)
            {
                var first = CivilCalendar.DaysFromCivil(year, Month, 1);
                days = first + (DayOfWeek - CivilCalendar.DayOfWeek(first) + 7) % 7 + (Week - 1) * 7;
                var monthEnd = first + CivilCalendar.DaysInMonth(year, Month);
                while (days >= monthEnd)
                {
                    days -= 7;
                }
            }
            else
            {
                days = CivilCalendar.DaysFromCivil(year, 1, 1) + (Kind == PosixTransitionDateKind.JulianNoLeapDay
                    ? Day - 1 + (Day >= 60 && CivilCalendar.IsLeapYear(year) ? 1 : 0)
                    : Day);
            }
            return days * 86400 + TimeOfDaySeconds - offsetBeforeSeconds;
        }
    }
}
