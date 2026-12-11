// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices.TimeZones
{
    // Proleptic Gregorian day arithmetic on days since 1970-01-01, without DateTime, for the time zone rules that
    // DateTime's own local-time conversions evaluate.
    internal static class CivilCalendar
    {
        internal const long SecondsPerDay = 86400;

        internal static bool IsLeapYear(int year) => year % 4 == 0 && (year % 100 != 0 || year % 400 == 0);

        internal static int DaysInMonth(int year, int month) =>
            month == 2 ? (IsLeapYear(year) ? 29 : 28) : 30 + ((month + (month >> 3)) & 1);

        // Howard Hinnant's days_from_civil.
        internal static long DaysFromCivil(int year, int month, int day)
        {
            long y = month <= 2 ? year - 1 : year;
            var era = (y >= 0 ? y : y - 399) / 400;
            var yearOfEra = y - era * 400;
            var dayOfYear = (153 * (month > 2 ? month - 3 : month + 9) + 2) / 5 + day - 1;
            var dayOfEra = yearOfEra * 365 + yearOfEra / 4 - yearOfEra / 100 + dayOfYear;
            return era * 146097 + dayOfEra - 719468;
        }

        // The Gregorian year containing days since 1970-01-01 (Howard Hinnant's civil_from_days, year only).
        internal static int YearFromDays(long days)
        {
            var z = days + 719468;
            var era = (z >= 0 ? z : z - 146096) / 146097;
            var dayOfEra = z - era * 146097;
            var yearOfEra = (dayOfEra - dayOfEra / 1460 + dayOfEra / 36524 - dayOfEra / 146096) / 365;
            var dayOfYear = dayOfEra - (365 * yearOfEra + yearOfEra / 4 - yearOfEra / 100);
            var monthIndex = (5 * dayOfYear + 2) / 153;
            return (int)(yearOfEra + era * 400 + (monthIndex >= 10 ? 1 : 0));
        }

        // 0 is Sunday.
        internal static int DayOfWeek(long days) => (int)(((days + 4) % 7 + 7) % 7);

        internal static long FloorDiv(long value, long divisor) =>
            value >= 0 ? value / divisor : -((-value + divisor - 1) / divisor);
    }
}
