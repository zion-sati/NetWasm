// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices.TimeZones
{
    internal sealed class TimeZoneTransitionResolver : ITimeZoneTransitionResolver
    {
        private const long UnixEpochTicks = 621355968000000000;
        private const long TicksPerSecond = 10_000_000;
        private const int MaxOffsetSeconds = 24 * 60 * 60;

        public LocalTimeOffset Resolve(
            TimeZoneDefinition zone,
            long ticks,
            LocalTimeBasis basis)
        {
            if (zone == null)
            {
                throw new ArgumentNullException();
            }
            var seconds = ToUnixSeconds(ticks);
            zone = zone.For(seconds);
            return basis == LocalTimeBasis.Utc
                ? ResolveUtc(zone, seconds)
                : ResolveLocal(
                    zone,
                    seconds,
                    basis == LocalTimeBasis.LocalAmbiguousDaylight);
        }

        // The period holding the instant; daylight saving time is ambiguous where the local time it gives is.
        private static LocalTimeOffset ResolveUtc(
            TimeZoneDefinition zone,
            long seconds)
        {
            var transitions = zone.Transitions;
            var low = 0;
            var high = transitions.Length - 1;
            var period = -1;
            while (low <= high)
            {
                var middle = low + (high - low) / 2;
                if (transitions[middle].UnixSeconds <= seconds)
                {
                    period = middle;
                    low = middle + 1;
                }
                else
                {
                    high = middle - 1;
                }
            }
            var offset = Offset(zone, period);
            var daylight = Daylight(zone, period);
            var ambiguousDaylight = daylight &&
                FindLocalPeriods(zone, AddSaturating(seconds, offset)).Count > 1;
            return Create(offset, daylight, ambiguousDaylight);
        }

        // As desktop .NET resolves a local time: the first period that holds it, except that when that period is daylight
        // saving time and the next one holds it too (an ambiguous time), the next one's offset, unless the time is the
        // daylight half by its DateTime; daylight saving time is reported only when the time is not ambiguous. A time in a
        // gap takes the standard offset of the period after the gap.
        private static LocalTimeOffset ResolveLocal(
            TimeZoneDefinition zone,
            long localSeconds,
            bool preferDaylight)
        {
            var periods = FindLocalPeriods(zone, localSeconds);
            if (periods.Count == 0)
            {
                return Create(zone.Transitions[periods.AfterGap].StandardOffsetSeconds, false, invalid: true);
            }
            var first = periods.First;
            var daylight = Daylight(zone, first);
            var nextHoldsIt = periods.Count > 1 && periods.Second == first + 1;
            var offset = daylight && nextHoldsIt && !preferDaylight
                ? Offset(zone, first + 1)
                : Offset(zone, first);
            return Create(offset, daylight && !nextHoldsIt);
        }

        // The offsets of an ambiguous local time's first two periods, the lower one first.
        public bool TryGetAmbiguousOffsets(
            TimeZoneDefinition zone,
            long localTicks,
            out int lowerOffsetSeconds,
            out int higherOffsetSeconds)
        {
            if (zone == null)
            {
                throw new ArgumentNullException();
            }
            var localSeconds = ToUnixSeconds(localTicks);
            zone = zone.For(localSeconds);
            var periods = FindLocalPeriods(zone, localSeconds);
            if (periods.Count < 2)
            {
                lowerOffsetSeconds = 0;
                higherOffsetSeconds = 0;
                return false;
            }
            var first = Offset(zone, periods.First);
            var second = Offset(zone, periods.Second);
            lowerOffsetSeconds = Math.Min(first, second);
            higherOffsetSeconds = Math.Max(first, second);
            return true;
        }

        // The periods (-1 for the one before the first transition) whose UTC span holds the local time less their offset:
        // the first two of them and how many there are, and, when none does, the period after the gap the time is in. Only
        // periods that start within a day of the time can hold it.
        private static LocalPeriods FindLocalPeriods(
            TimeZoneDefinition zone,
            long localSeconds)
        {
            var transitions = zone.Transitions;
            var count = 0;
            var first = 0;
            var second = 0;
            var afterGap = -1;
            var limit = AddSaturating(localSeconds, MaxOffsetSeconds);
            for (var period = FindFirstRelevantTransition(transitions, localSeconds) - 1;
                period < transitions.Length;
                period++)
            {
                var start = period < 0 ? long.MinValue : transitions[period].UnixSeconds;
                var end = period + 1 < transitions.Length ? transitions[period + 1].UnixSeconds : long.MaxValue;
                var utc = AddSaturating(localSeconds, -Offset(zone, period));
                if (utc < start)
                {
                    if (afterGap < 0)
                    {
                        afterGap = period;
                    }
                }
                else if (utc < end)
                {
                    if (count == 0)
                    {
                        first = period;
                    }
                    else if (count == 1)
                    {
                        second = period;
                    }
                    count++;
                }
                if (start > limit)
                {
                    break;
                }
            }
            return new LocalPeriods(count, first, second, afterGap);
        }

        private static int Offset(TimeZoneDefinition zone, int period) =>
            period < 0 ? zone.InitialOffsetSeconds : zone.Transitions[period].OffsetSeconds;

        private static bool Daylight(TimeZoneDefinition zone, int period) =>
            period < 0 ? zone.InitialDaylightSavingTime : zone.Transitions[period].IsDaylightSavingTime;

        private static int FindFirstRelevantTransition(
            TimeZoneTransition[] transitions,
            long localSeconds)
        {
            var target = AddSaturating(localSeconds, -MaxOffsetSeconds);
            var low = 0;
            var high = transitions.Length;
            while (low < high)
            {
                var middle = low + (high - low) / 2;
                if (transitions[middle].UnixSeconds < target)
                {
                    low = middle + 1;
                }
                else
                {
                    high = middle;
                }
            }
            return low;
        }

        private static long ToUnixSeconds(long ticks)
        {
            var delta = ticks - UnixEpochTicks;
            return delta >= 0
                ? delta / TicksPerSecond
                : -((-delta + TicksPerSecond - 1) / TicksPerSecond);
        }

        private static long AddSaturating(long value, int offset) =>
            offset > 0 && value > long.MaxValue - offset
                ? long.MaxValue
                : offset < 0 && value < long.MinValue - offset
                    ? long.MinValue
                    : value + offset;

        private static LocalTimeOffset Create(
            int seconds,
            bool daylight,
            bool ambiguousDaylight = false,
            bool invalid = false) =>
            new((long)seconds * TicksPerSecond, daylight, ambiguousDaylight, invalid);

        private readonly struct LocalPeriods(int count, int first, int second, int afterGap)
        {
            internal int Count { get; } = count;

            internal int First { get; } = first;

            internal int Second { get; } = second;

            internal int AfterGap { get; } = afterGap;
        }
    }
}
