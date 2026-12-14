// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices.TimeZones
{
    // A zone as its TZif file describes it: the offset before the first transition, the transitions, and the footer's
    // POSIX rule, which continues the zone after the last transition; or a custom zone, its adjustment rules carrying it
    // by year. The raw TZif tables (transition times, their local time types, the types and the abbreviation characters)
    // stay for TimeZoneInfo's adjustment rules and names.
    internal sealed class TimeZoneDefinition
    {
        private FutureWindow? _window;

        internal TimeZoneDefinition(
            string name,
            int initialOffsetSeconds,
            bool initialDaylightSavingTime,
            TimeZoneTransition[] transitions,
            PosixFutureRule? futureRule = null,
            TimeZoneTzifTables? tables = null,
            int baseUtcOffsetSeconds = 0,
            string? standardAbbreviation = null,
            string? daylightAbbreviation = null,
            bool endsAtBaseUtcOffset = false,
            ITimeZoneYearRules? yearRules = null)
        {
            Name = name ?? throw new ArgumentNullException();
            Transitions = transitions ?? throw new ArgumentNullException();
            InitialOffsetSeconds = initialOffsetSeconds;
            InitialDaylightSavingTime = initialDaylightSavingTime;
            FutureRule = futureRule;
            Tables = tables;
            BaseUtcOffsetSeconds = baseUtcOffsetSeconds;
            StandardAbbreviation = standardAbbreviation;
            DaylightAbbreviation = daylightAbbreviation;
            EndsAtBaseUtcOffset = endsAtBaseUtcOffset;
            YearRules = yearRules ?? (futureRule == null ? null : new TzifFooterYearRules(this, futureRule));
        }

        internal string Name { get; }

        internal int InitialOffsetSeconds { get; }

        internal bool InitialDaylightSavingTime { get; }

        internal TimeZoneTransition[] Transitions { get; }

        internal PosixFutureRule? FutureRule { get; }

        internal TimeZoneTzifTables? Tables { get; }

        // TimeZoneInfo's base offset (whole minutes) and the standard and daylight abbreviations in effect when the zone
        // was read; set by TimeZoneInfoTzifReader.
        internal int BaseUtcOffsetSeconds { get; }

        internal string? StandardAbbreviation { get; }

        internal string? DaylightAbbreviation { get; }

        // Whether the footer's rule ends after the zone's last local instant of year 9999, the base offset following it as
        // standard time, as desktop .NET's TimeZoneInfo has it (its rule ends on 9999-12-31 local time).
        internal bool EndsAtBaseUtcOffset { get; }

        // The rules that carry the zone by year where its own transitions do not: the footer's rule, or a custom zone's.
        internal ITimeZoneYearRules? YearRules { get; }

        // The definition that answers for an instant within a day of seconds (UTC or local): this one, or, where year rules
        // carry the zone, the window of the surrounding years they give. The last window is kept.
        internal TimeZoneDefinition For(long seconds)
        {
            var rules = YearRules;
            if (rules == null || seconds < rules.Start)
            {
                return this;
            }
            var year = CivilCalendar.YearFromDays(CivilCalendar.FloorDiv(seconds, CivilCalendar.SecondsPerDay));
            var window = _window;
            if (window == null || window.Year != year)
            {
                _window = window = new FutureWindow(year, rules.CreateWindow(year));
            }
            return window.Definition;
        }

        private sealed class FutureWindow(int year, TimeZoneDefinition definition)
        {
            internal int Year { get; } = year;

            internal TimeZoneDefinition Definition { get; } = definition;
        }
    }
}
