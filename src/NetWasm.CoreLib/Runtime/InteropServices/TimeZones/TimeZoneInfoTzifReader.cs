// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices.TimeZones
{
    // Reads a TZif file into the definition TimeZoneInfo and the local clock answer from, with the offsets desktop .NET
    // gives on Linux, where TimeZoneInfo carries whole minutes:
    // - the base offset is the last standard offset in effect now (of every type when the file has no transitions),
    //   truncated to minutes, with that type's abbreviation and the last daylight one;
    // - each period's offset is the base plus its difference from the base truncated to minutes, as desktop's
    //   TZif_CalculateTransitionOffsetFromBase truncates it (dropping whole days of the difference), kept within ±14 hours;
    // - before the first transition after 0001-01-01 the first standard type applies;
    // - after the last transition the footer's rule applies with its transition times of day as desktop's TransitionTime
    //   holds them: whole days dropped, and a negative time read as that time before the end of the transition's day.
    //   A rule desktop cannot express (a zero-based day of the year from March on) leaves the last period in effect;
    // - a daylight period's standard offset (what a local time in the gap before it takes) is the base;
    // - the footer's rule ends with year 9999 in local time, and the base offset follows it as standard time.
    internal sealed class TimeZoneInfoTzifReader : ITimeZoneTzifReader
    {
        private const int SecondsPerHour = 3600;
        private const int SecondsPerDay = 24 * SecondsPerHour;
        private const int MaxOffsetSeconds = 14 * SecondsPerHour;
        private const long UnixMinSeconds = -62135596800;
        private const long UnixEpochTicks = 621355968000000000;
        private const long TicksPerSecond = 10_000_000;

        private readonly ITimeZoneTzifReader _tzif;
        private readonly Func<DateTime> _utcNow;

        internal TimeZoneInfoTzifReader(ITimeZoneTzifReader tzif)
            : this(tzif, static () => DateTime.UtcNow)
        {
        }

        internal TimeZoneInfoTzifReader(ITimeZoneTzifReader tzif, Func<DateTime> utcNow)
        {
            _tzif = tzif ?? throw new ArgumentNullException();
            _utcNow = utcNow ?? throw new ArgumentNullException();
        }

        public TimeZoneDefinition Read(string name, byte[] tzif)
        {
            var file = _tzif.Read(name, tzif);
            var tables = file.Tables ?? throw new ArgumentNullException();
            var now = FloorSeconds(_utcNow().Ticks - UnixEpochTicks);
            var baseOffset = BaseOffset(tables, now, out var standardAbbreviation, out var daylightAbbreviation);

            var times = tables.TransitionTimes;
            var types = tables.Types;
            var first = 0;
            while (first < times.Length && times[first] < UnixMinSeconds)
            {
                first++;
            }
            var transitions = new TimeZoneTransition[times.Length - first];
            for (var index = first; index < times.Length; index++)
            {
                var type = types[tables.TransitionTypes[index]];
                var offset = Offset(type.OffsetSeconds, baseOffset);
                transitions[index - first] = new TimeZoneTransition(
                    times[index],
                    offset,
                    type.IsDaylightSavingTime,
                    type.IsDaylightSavingTime ? baseOffset : offset);
            }

            // Before the first transition after 0001-01-01: the first standard type; without transitions, the base offset.
            var early = EarlyType(types);
            var initialOffset = times.Length == 0 ? baseOffset : Offset(early.OffsetSeconds, baseOffset);
            var initialDaylight = times.Length != 0 && early.IsDaylightSavingTime && initialOffset != baseOffset;

            // From the last transition on (from 0001-01-01 when every transition is before it): the footer's rule, or the
            // last period's offset, daylight saving time only where it differs from the base.
            PosixFutureRule? futureRule = null;
            if (times.Length != 0)
            {
                var lastType = types[tables.TransitionTypes[times.Length - 1]];
                var lastOffset = Offset(lastType.OffsetSeconds, baseOffset);
                var lastDaylight = lastType.IsDaylightSavingTime && lastOffset != baseOffset;
                if (tables.Footer != null)
                {
                    if (file.FutureRule != null)
                    {
                        futureRule = FutureRule(file.FutureRule, baseOffset);
                    }
                    else
                    {
                        lastOffset = Offset(PosixFutureRule.ParseStandardOffset(tables.Footer), baseOffset);
                        lastDaylight = false;
                    }
                }
                if (futureRule == null)
                {
                    if (transitions.Length == 0)
                    {
                        initialOffset = lastOffset;
                        initialDaylight = lastDaylight;
                    }
                    else
                    {
                        transitions[transitions.Length - 1] = new TimeZoneTransition(
                            transitions[transitions.Length - 1].UnixSeconds,
                            lastOffset,
                            lastDaylight,
                            lastDaylight ? baseOffset : lastOffset);
                    }
                }
            }

            return new TimeZoneDefinition(
                name,
                initialOffset,
                initialDaylight,
                transitions,
                futureRule,
                tables,
                baseOffset,
                standardAbbreviation,
                daylightAbbreviation,
                endsAtBaseUtcOffset: true);
        }

        // A type's offset as TimeZoneInfo carries it: the base plus the difference truncated to minutes, within ±14 hours.
        private static int Offset(int offsetSeconds, int baseOffset) =>
            Clamp(baseOffset + Truncate(offsetSeconds - baseOffset));

        // The last standard type's offset (truncated to minutes) and abbreviation among the transitions up to now, and
        // the last daylight type's abbreviation; every type's when there are no transitions.
        private static int BaseOffset(
            TimeZoneTzifTables tables,
            long now,
            out string? standardAbbreviation,
            out string? daylightAbbreviation)
        {
            var baseOffset = 0;
            standardAbbreviation = null;
            daylightAbbreviation = null;
            var times = tables.TransitionTimes;
            var count = 0;
            while (count < times.Length && times[count] <= now)
            {
                count++;
            }
            var all = times.Length == 0;
            for (var index = 0; index < (all ? tables.Types.Length : count); index++)
            {
                var type = tables.Types[all ? index : tables.TransitionTypes[index]];
                var abbreviation = Abbreviation(tables.Abbreviations, type.AbbreviationIndex);
                if (type.IsDaylightSavingTime)
                {
                    daylightAbbreviation = abbreviation;
                }
                else
                {
                    baseOffset = type.OffsetSeconds;
                    standardAbbreviation = abbreviation;
                }
            }
            return Truncate(baseOffset);
        }

        private static string Abbreviation(string abbreviations, int index)
        {
            var end = abbreviations.IndexOf('\0', index);
            return end > 0 ? abbreviations.Substring(index, end - index) : abbreviations.Substring(index);
        }

        private static TimeZoneLocalTimeType EarlyType(TimeZoneLocalTimeType[] types)
        {
            foreach (var type in types)
            {
                if (!type.IsDaylightSavingTime)
                {
                    return type;
                }
            }
            return types[0];
        }

        // The footer's rule with desktop's offsets: the standard offset from the base, and daylight saving time's delta
        // from the standard offset, each truncated to minutes; null when desktop cannot express a transition.
        private static PosixFutureRule? FutureRule(PosixFutureRule rule, int baseOffset)
        {
            if (!Expressible(rule.Start) || !Expressible(rule.End))
            {
                return null;
            }
            var standardDelta = Truncate(rule.StandardOffsetSeconds - baseOffset);
            var daylightDelta = Truncate(Truncate(rule.DaylightOffsetSeconds - baseOffset) - standardDelta);
            var standard = baseOffset + standardDelta;
            var daylight = standard + daylightDelta;
            var adjustment = daylight > MaxOffsetSeconds ? MaxOffsetSeconds - daylight : daylight < -MaxOffsetSeconds ? -MaxOffsetSeconds - daylight : 0;
            return new PosixFutureRule(
                standard + adjustment,
                daylight + adjustment,
                TimeOfDay(rule.Start),
                TimeOfDay(rule.End));
        }

        private static bool Expressible(PosixTransitionRule transition) =>
            transition.Kind != PosixTransitionDateKind.ZeroBasedDayOfYear || transition.Day < 59;

        private static PosixTransitionRule TimeOfDay(PosixTransitionRule transition)
        {
            var seconds = transition.TimeOfDaySeconds;
            var time = seconds / SecondsPerHour % 24 * SecondsPerHour + seconds / 60 % 60 * 60 + seconds % 60;
            return new PosixTransitionRule(
                transition.Kind,
                transition.Month,
                transition.Week,
                transition.DayOfWeek,
                transition.Day,
                time < 0 ? time + SecondsPerDay : time);
        }

        // An offset difference in whole minutes, as TimeSpan(hours, minutes, 0) of its hour and minute components.
        private static int Truncate(int seconds) =>
            seconds % 60 == 0 ? seconds : seconds / SecondsPerHour % 24 * SecondsPerHour + seconds / 60 % 60 * 60;

        private static int Clamp(int offset) =>
            offset > MaxOffsetSeconds ? MaxOffsetSeconds : offset < -MaxOffsetSeconds ? -MaxOffsetSeconds : offset;

        private static long FloorSeconds(long ticks) =>
            ticks >= 0 ? ticks / TicksPerSecond : -((-ticks + TicksPerSecond - 1) / TicksPerSecond);
    }
}
