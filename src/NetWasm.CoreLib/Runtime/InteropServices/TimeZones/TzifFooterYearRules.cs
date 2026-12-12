// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices.TimeZones
{
    using System.Collections.Generic;

    // A TZif footer's rule continuing a zone after its last transition: the transitions of the surrounding years, with
    // the last TZif transitions before them.
    internal sealed class TzifFooterYearRules : ITimeZoneYearRules
    {
        private const int MaxOffsetSeconds = 24 * 60 * 60;
        private const int MaxYear = 9999;

        // 10000-01-01T00:00, in seconds from the Unix epoch.
        private const long EndOfYear9999Seconds = 253402300800;

        private readonly TimeZoneDefinition _zone;
        private readonly PosixFutureRule _rule;

        internal TzifFooterYearRules(TimeZoneDefinition zone, PosixFutureRule rule)
        {
            _zone = zone ?? throw new ArgumentNullException();
            _rule = rule ?? throw new ArgumentNullException();
            var transitions = zone.Transitions;
            Start = transitions.Length == 0
                ? long.MinValue
                : transitions[transitions.Length - 1].UnixSeconds - 2 * MaxOffsetSeconds;
        }

        public long Start { get; }

        public TimeZoneDefinition CreateWindow(int year)
        {
            var zone = _zone;
            var last = zone.Transitions.Length == 0 ? long.MinValue : zone.Transitions[zone.Transitions.Length - 1].UnixSeconds;
            var windowStart = (CivilCalendar.DaysFromCivil(year - 1, 1, 1) - 1) * CivilCalendar.SecondsPerDay;
            var offset = zone.InitialOffsetSeconds;
            var daylight = zone.InitialDaylightSavingTime;
            var before = long.MinValue;
            var transitions = new List<TimeZoneTransition>(8);
            foreach (var transition in zone.Transitions)
            {
                if (transition.UnixSeconds < windowStart)
                {
                    offset = transition.OffsetSeconds;
                    daylight = transition.IsDaylightSavingTime;
                    before = transition.UnixSeconds;
                }
                else
                {
                    transitions.Add(transition);
                }
            }
            for (var ruleYear = year - 2; ruleYear <= year + 1; ruleYear++)
            {
                if (ruleYear is < 1 or > MaxYear)
                {
                    continue;
                }
                var start = _rule.StartIn(ruleYear);
                var end = _rule.EndIn(ruleYear);
                var startFirst = start.UnixSeconds <= end.UnixSeconds;
                AddRuleTransition(startFirst ? start : end, last, windowStart, transitions, ref offset, ref daylight, ref before);
                AddRuleTransition(startFirst ? end : start, last, windowStart, transitions, ref offset, ref daylight, ref before);
            }
            if (zone.EndsAtBaseUtcOffset && year + 1 >= MaxYear)
            {
                AddEndOfRule(transitions, offset, daylight);
            }
            return new TimeZoneDefinition(zone.Name, offset, daylight, transitions.ToArray());
        }

        // A rule transition after the last TZif transition joins the window, or, before the window, sets the state the
        // window starts in.
        private static void AddRuleTransition(
            TimeZoneTransition transition,
            long last,
            long windowStart,
            List<TimeZoneTransition> transitions,
            ref int offset,
            ref bool daylight,
            ref long before)
        {
            if (transition.UnixSeconds <= last)
            {
                return;
            }
            if (transition.UnixSeconds >= windowStart)
            {
                transitions.Add(transition);
            }
            else if (transition.UnixSeconds > before)
            {
                offset = transition.OffsetSeconds;
                daylight = transition.IsDaylightSavingTime;
                before = transition.UnixSeconds;
            }
        }

        // After the last local instant of year 9999 under the offset in effect then, the base offset as standard time.
        private void AddEndOfRule(List<TimeZoneTransition> transitions, int offset, bool daylight)
        {
            if (transitions.Count != 0)
            {
                offset = transitions[transitions.Count - 1].OffsetSeconds;
                daylight = transitions[transitions.Count - 1].IsDaylightSavingTime;
            }
            var end = EndOfYear9999Seconds - offset;
            var baseOffset = _zone.BaseUtcOffsetSeconds;
            if ((offset != baseOffset || daylight) &&
                (transitions.Count == 0 || end > transitions[transitions.Count - 1].UnixSeconds))
            {
                transitions.Add(new TimeZoneTransition(end, baseOffset, false));
            }
        }
    }
}
