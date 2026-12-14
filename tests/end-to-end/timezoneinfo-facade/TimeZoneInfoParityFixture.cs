// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

#pragma warning disable CS0618 // System.TimeZone is obsolete; its answers are compared too.
#nullable disable

namespace NetWasm.Tests.TimeZoneInfoParity.Fixture;

// Each input is one area of TimeZoneInfo's public behavior, written as text and returned as its hash, so desktop .NET
// and NetWasm answer the same program over the same zones. An input of 1000 or more also writes the text, to show
// where the two differ. Areas 16 and 17 look up ids that name a directory of the data or no zone, area 18 holds the
// custom zones that need desktop's year-by-year transitions, and area 19 the ends of DateTime's range.
public static class EntryPoint
{
    public const int AreaCount = 20;
    public const int EchoBase = 1000;

    // The answer for an area that threw outside its own checks, as a zone missing from the data makes both sides do.
    public const int AreaFailed = int.MinValue;

    // The zones both sides carry: the asset's selection, and the desktop oracle's zoneinfo directory.
    internal static readonly string[] Zones =
    [
        "UTC", "America/New_York", "Australia/Melbourne", "Europe/London", "Europe/Dublin", "Asia/Kolkata",
        "Australia/Lord_Howe", "America/Sao_Paulo", "Pacific/Apia", "Africa/Casablanca", "Antarctica/Troll",
        "America/St_Johns", "Asia/Tehran", "Pacific/Kiritimati", "Etc/GMT+5", "Asia/Kathmandu", "Pacific/Chatham",
        "America/Phoenix", "Europe/Moscow", "Asia/Jerusalem", "America/Nuuk",
    ];

    private static readonly int[] ScanYears = [2024, 2040, 2100];

    public static int Run(int input)
    {
        var echo = input >= EchoBase;
        var area = echo ? input - EchoBase : input;
        var text = Text(area, out var failed);
        // Only an echo writes: desktop's batch oracle answers on stdout. A failed area's text ends with its exception and
        // stack.
        if (echo)
        {
            Console.Out.Write("=== area " + area.ToString(CultureInfo.InvariantCulture) + "\n" + text);
        }
        return failed ? AreaFailed : Hash(text);
    }

    public static string Text(int area) => Text(area, out _);

    private static string Text(int area, out bool failed)
    {
        failed = false;
        var text = new StringBuilder();
        try
        {
            // Each area starts from an empty cache: NetWasm's oracle runs each input in a fresh instance, desktop's in
            // one process.
            TimeZoneInfo.ClearCachedData();
            switch (area)
            {
                case 0: Identity(text); break;
                case 1: UtcScan(text); break;
                case 2: LocalScan(text); break;
                case 3: AmbiguousOffsets(text); break;
                case 4: Conversions(text); break;
                case 5: Lookup(text); break;
                case 6: SystemZones(text); break;
                case 7: Rules(text); break;
                case 8: CustomZones(text, CustomCases()); break;
                case 9: RuleApis(text); break;
                case 10: LocalZone(text); break;
                case 11: Serialization(text); break;
                case 12: IdConversion(text); break;
                case 13: Messages(text); break;
                case 14: LegacyTimeZone(text); break;
                case 15: LocalDateTimes(text); break;
                case 16: DirectoryLookup(text); break;
                case 17: MissingZoneInnerException(text); break;
                case 18: CustomZones(text, CustomCasesOverTransitionYears()); break;
                case 19: EdgesOfTime(text); break;
                default: text.Append("no area\n"); break;
            }
        }
        catch (Exception exception)
        {
            failed = true;
            text.Append("AREA EXCEPTION ").Append(Name(exception)).Append('\n').Append(exception).Append('\n');
        }
        return text.ToString();
    }

    private static int Hash(string text)
    {
        unchecked
        {
            var hash = (int)2166136261;
            foreach (var character in text)
            {
                hash = (hash ^ character) * 16777619;
            }
            return hash & 0x7fffffff;
        }
    }

    private static void Identity(StringBuilder text)
    {
        foreach (var id in Zones)
        {
            Line(text, id, () => Describe(TimeZoneInfo.FindSystemTimeZoneById(id)));
        }
        Line(text, "Utc", () => Describe(TimeZoneInfo.Utc));
        Line(text, "Local", () => Describe(TimeZoneInfo.Local));
    }

    private static string Describe(TimeZoneInfo zone) =>
        zone.Id + " | " + zone.DisplayName + " | " + zone.StandardName + " | " + zone.DaylightName + " | " +
        S(zone.BaseUtcOffset) + " | " + zone.SupportsDaylightSavingTime + " | " + zone.HasIanaId + " | " + zone;

    // UTC instants every 15 minutes through each scan year: the offset and daylight flag where they change, and a
    // grid of historical and far instants.
    private static void UtcScan(StringBuilder text)
    {
        foreach (var id in Zones)
        {
            var zone = TimeZoneInfo.FindSystemTimeZoneById(id);
            foreach (var year in ScanYears)
            {
                var previous = new UtcState(TimeSpan.MinValue, false);
                var instant = new DateTime(year, 1, 1, 0, 0, 0, DateTimeKind.Utc);
                var end = instant.AddYears(1);
                for (; instant < end; instant = instant.AddMinutes(15))
                {
                    var state = new UtcState(zone.GetUtcOffset(instant), zone.IsDaylightSavingTime(instant));
                    if (state != previous)
                    {
                        text.Append(id).Append(" utc ").Append(D(instant)).Append(' ').Append(state).Append('\n');
                        previous = state;
                    }
                }
            }
            foreach (var instant in GridInstants())
            {
                var offset = new DateTimeOffset(instant);
                text.Append(id).Append(" grid ").Append(D(instant)).Append(' ')
                    .Append(Try(() => S(zone.GetUtcOffset(instant)) + " " + zone.IsDaylightSavingTime(instant)))
                    .Append(" dto ")
                    .Append(Try(() => S(zone.GetUtcOffset(offset)) + " " + zone.IsDaylightSavingTime(offset) + " " +
                        zone.IsAmbiguousTime(offset)))
                    .Append('\n');
            }
        }
    }

    private static IEnumerable<DateTime> GridInstants()
    {
        yield return DateTime.SpecifyKind(DateTime.MinValue, DateTimeKind.Utc);
        foreach (var year in new[] { 1, 1800, 1850, 1883, 1900, 1918, 1942, 1950, 1970, 1990, 2000, 2010, 2037, 2038,
            2050, 2200, 2500, 9999 })
        {
            yield return new DateTime(year, 1, 15, 12, 0, 0, DateTimeKind.Utc);
            yield return new DateTime(year, 7, 15, 12, 0, 0, DateTimeKind.Utc);
        }
        yield return DateTime.SpecifyKind(DateTime.MaxValue, DateTimeKind.Utc);
    }

    // Unspecified local times every 15 minutes through each scan year: offset, daylight, ambiguous and invalid where
    // any of them changes.
    private static void LocalScan(StringBuilder text)
    {
        foreach (var id in Zones)
        {
            var zone = TimeZoneInfo.FindSystemTimeZoneById(id);
            foreach (var year in ScanYears)
            {
                var previous = new LocalState(TimeSpan.MinValue, false, false, false);
                var local = new DateTime(year, 1, 1, 0, 0, 0, DateTimeKind.Unspecified);
                var end = local.AddYears(1);
                for (; local < end; local = local.AddMinutes(15))
                {
                    var state = LocalState.Of(zone, local);
                    if (state != previous)
                    {
                        text.Append(id).Append(" local ").Append(D(local)).Append(' ').Append(state).Append('\n');
                        previous = state;
                    }
                }
            }
            foreach (var instant in GridInstants())
            {
                var local = DateTime.SpecifyKind(instant, DateTimeKind.Unspecified);
                text.Append(id).Append(" grid ").Append(D(local)).Append(' ')
                    .Append(Try(() => S(zone.GetUtcOffset(local)) + " " + zone.IsDaylightSavingTime(local) + " " +
                        zone.IsAmbiguousTime(local) + " " + zone.IsInvalidTime(local)))
                    .Append('\n');
            }
            // A Utc or Local kind asks about the instant, not the clock reading.
            var utc = new DateTime(2024, 4, 6, 16, 30, 0, DateTimeKind.Utc);
            var localKind = new DateTime(2024, 4, 7, 2, 30, 0, DateTimeKind.Local);
            text.Append(id).Append(" kinds ")
                .Append(Try(() => zone.IsAmbiguousTime(utc) + " " + zone.IsInvalidTime(utc) + " " +
                    zone.IsDaylightSavingTime(utc)))
                .Append(' ')
                .Append(Try(() => zone.IsAmbiguousTime(localKind) + " " + zone.IsInvalidTime(localKind) + " " +
                    zone.IsDaylightSavingTime(localKind) + " " + S(zone.GetUtcOffset(localKind))))
                .Append('\n');
        }
    }

    private static void AmbiguousOffsets(StringBuilder text)
    {
        foreach (var id in Zones)
        {
            var zone = TimeZoneInfo.FindSystemTimeZoneById(id);
            foreach (var year in new[] { 2024, 2100 })
            {
                var wasAmbiguous = false;
                var local = new DateTime(year, 1, 1, 0, 0, 0, DateTimeKind.Unspecified);
                var end = local.AddYears(1);
                for (; local < end; local = local.AddMinutes(15))
                {
                    var ambiguous = zone.IsAmbiguousTime(local);
                    if (ambiguous && !wasAmbiguous)
                    {
                        var at = local;
                        text.Append(id).Append(' ').Append(D(at)).Append(' ')
                            .Append(Try(() => Offsets(zone.GetAmbiguousTimeOffsets(at)))).Append('\n');
                        foreach (var offset in zone.GetAmbiguousTimeOffsets(at))
                        {
                            var instant = new DateTimeOffset(at, offset);
                            text.Append(id).Append(" dto ").Append(D(at)).Append(' ').Append(S(offset)).Append(' ')
                                .Append(Try(() => Offsets(zone.GetAmbiguousTimeOffsets(instant)))).Append(' ')
                                .Append(zone.IsAmbiguousTime(instant)).Append('\n');
                        }
                        var utc = DateTime.SpecifyKind(at - zone.GetUtcOffset(at), DateTimeKind.Utc);
                        text.Append(id).Append(" utc ").Append(D(utc)).Append(' ')
                            .Append(Try(() => Offsets(zone.GetAmbiguousTimeOffsets(utc)))).Append('\n');
                    }
                    wasAmbiguous = ambiguous;
                }
            }
            var plain = new DateTime(2024, 6, 1, 12, 0, 0);
            text.Append(id).Append(" plain ").Append(Try(() => Offsets(zone.GetAmbiguousTimeOffsets(plain))))
                .Append(' ').Append(Try(() => Offsets(zone.GetAmbiguousTimeOffsets(new DateTimeOffset(plain,
                    zone.GetUtcOffset(plain)))))).Append('\n');
        }
    }

    private static string Offsets(TimeSpan[] offsets)
    {
        var text = new StringBuilder();
        foreach (var offset in offsets)
        {
            text.Append(S(offset)).Append(',');
        }
        return text.ToString();
    }

    private static readonly string[] ConversionZones =
        ["UTC", "America/New_York", "Australia/Melbourne", "Australia/Lord_Howe", "Asia/Kolkata", "Pacific/Apia",
            "Europe/Dublin"];

    private static void Conversions(StringBuilder text)
    {
        var instants = new List<DateTime>();
        foreach (var instant in GridInstants())
        {
            instants.Add(instant);
        }
        foreach (var (start, count) in new[]
        {
            (new DateTime(2024, 3, 10, 5, 0, 0, DateTimeKind.Utc), 16),
            (new DateTime(2024, 11, 3, 4, 0, 0, DateTimeKind.Utc), 16),
            (new DateTime(2024, 4, 6, 14, 0, 0, DateTimeKind.Utc), 16),
            (new DateTime(2024, 10, 5, 14, 0, 0, DateTimeKind.Utc), 16),
            (new DateTime(2011, 12, 29, 8, 0, 0, DateTimeKind.Utc), 24),
        })
        {
            for (var index = 0; index < count; index++)
            {
                instants.Add(start.AddMinutes(30 * index));
            }
        }

        foreach (var id in ConversionZones)
        {
            var zone = TimeZoneInfo.FindSystemTimeZoneById(id);
            foreach (var utc in instants)
            {
                var local = Try(() => D(TimeZoneInfo.ConvertTimeFromUtc(utc, zone)));
                var viaConvert = Try(() => D(TimeZoneInfo.ConvertTime(utc, zone)));
                var viaOffset = Try(() => O(TimeZoneInfo.ConvertTime(new DateTimeOffset(utc), zone)));
                var viaId = Try(() => D(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(utc, id)));
                var viaIdOffset = Try(() => O(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(new DateTimeOffset(utc), id)));
                text.Append(id).Append(" from ").Append(D(utc)).Append(' ').Append(local).Append(' ')
                    .Append(viaConvert).Append(' ').Append(viaOffset).Append(' ').Append(viaId).Append(' ')
                    .Append(viaIdOffset).Append('\n');
            }
        }

        // Clock readings across each transition, converted between every pair.
        var readings = new List<DateTime>();
        foreach (var (start, count) in new[]
        {
            (new DateTime(2024, 3, 10, 0, 0, 0), 16),
            (new DateTime(2024, 11, 3, 0, 0, 0), 16),
            (new DateTime(2024, 4, 7, 0, 0, 0), 16),
            (new DateTime(2024, 10, 6, 0, 0, 0), 16),
            (new DateTime(2011, 12, 29, 22, 0, 0), 8),
            (new DateTime(2011, 12, 31, 0, 0, 0), 4),
            (DateTime.MinValue, 2),
            (DateTime.MaxValue.AddHours(-1), 2),
        })
        {
            for (var index = 0; index < count; index++)
            {
                readings.Add(start.AddMinutes(30 * index));
            }
        }
        foreach (var sourceId in ConversionZones)
        {
            var source = TimeZoneInfo.FindSystemTimeZoneById(sourceId);
            foreach (var destinationId in ConversionZones)
            {
                var destination = TimeZoneInfo.FindSystemTimeZoneById(destinationId);
                foreach (var reading in readings)
                {
                    text.Append(sourceId).Append(" > ").Append(destinationId).Append(' ').Append(D(reading)).Append(' ')
                        .Append(Try(() => D(TimeZoneInfo.ConvertTime(reading, source, destination))))
                        .Append('\n');
                }
            }
            foreach (var reading in readings)
            {
                text.Append(sourceId).Append(" toUtc ").Append(D(reading)).Append(' ')
                    .Append(Try(() => D(TimeZoneInfo.ConvertTimeToUtc(reading, source)))).Append(' ')
                    .Append(Try(() => D(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(reading, sourceId, "UTC"))))
                    .Append('\n');
            }
        }

        // Kinds against the source zone.
        var melbourne = TimeZoneInfo.FindSystemTimeZoneById("Australia/Melbourne");
        var newYork = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
        var utcKind = new DateTime(2024, 7, 15, 12, 0, 0, DateTimeKind.Utc);
        var localKind = new DateTime(2024, 7, 15, 12, 0, 0, DateTimeKind.Local);
        var unspecified = new DateTime(2024, 7, 15, 12, 0, 0);
        text.Append("kinds ")
            .Append(Try(() => D(TimeZoneInfo.ConvertTime(utcKind, newYork, melbourne)))).Append(' ')
            .Append(Try(() => D(TimeZoneInfo.ConvertTime(localKind, newYork, melbourne)))).Append(' ')
            .Append(Try(() => D(TimeZoneInfo.ConvertTime(utcKind, TimeZoneInfo.Utc, melbourne)))).Append(' ')
            .Append(Try(() => D(TimeZoneInfo.ConvertTime(localKind, TimeZoneInfo.Local, newYork)))).Append(' ')
            .Append(Try(() => D(TimeZoneInfo.ConvertTime(localKind, newYork)))).Append(' ')
            .Append(Try(() => D(TimeZoneInfo.ConvertTime(unspecified, newYork)))).Append(' ')
            .Append(Try(() => D(TimeZoneInfo.ConvertTime(utcKind, TimeZoneInfo.Utc)))).Append(' ')
            .Append(Try(() => D(TimeZoneInfo.ConvertTime(localKind, TimeZoneInfo.Local)))).Append(' ')
            .Append(Try(() => D(TimeZoneInfo.ConvertTime(unspecified, TimeZoneInfo.Local)))).Append(' ')
            .Append(Try(() => D(TimeZoneInfo.ConvertTime(unspecified, TimeZoneInfo.Utc)))).Append(' ')
            .Append(Try(() => D(TimeZoneInfo.ConvertTimeToUtc(unspecified)))).Append(' ')
            .Append(Try(() => D(TimeZoneInfo.ConvertTimeToUtc(localKind)))).Append(' ')
            .Append(Try(() => D(TimeZoneInfo.ConvertTimeToUtc(utcKind)))).Append(' ')
            .Append(Try(() => D(TimeZoneInfo.ConvertTimeFromUtc(unspecified, newYork)))).Append(' ')
            .Append(Try(() => D(TimeZoneInfo.ConvertTimeFromUtc(localKind, newYork)))).Append(' ')
            .Append(Try(() => D(TimeZoneInfo.ConvertTimeToUtc(utcKind, newYork)))).Append(' ')
            .Append(Try(() => D(TimeZoneInfo.ConvertTimeToUtc(localKind, newYork)))).Append(' ')
            .Append(Try(() => D(TimeZoneInfo.ConvertTime(unspecified, null!, newYork)))).Append(' ')
            .Append(Try(() => D(TimeZoneInfo.ConvertTime(unspecified, newYork, null!)))).Append(' ')
            .Append(Try(() => D(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(unspecified, null!)))).Append(' ')
            .Append(Try(() => D(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(unspecified, "Not/AZone"))))
            .Append('\n');
    }

    private static readonly string[] LookupIds =
    [
        "UTC", "utc", "Utc", "Etc/UTC", "etc/utc", "GMT", "Etc/GMT", "Etc/GMT+5", "etc/gmt+5", "Universal", "Zulu",
        "Etc/Universal", "Etc/Zulu", "UCT", "Etc/UCT", "America/New_York", "america/new_york", "AMERICA/NEW_YORK",
        "US/Eastern", "Asia/Calcutta", "Australia/Victoria", "Eastern Standard Time", "AUS Eastern Standard Time",
        "Pacific/Not_A_Zone", "", " ", "../etc/passwd", "/America/New_York", "zone.tab",
        "tzdata.zi", "version", "posixrules", "localtime", "Factory", "America\\New_York", "America/New_York ",
        "Australia/Melbourne\0", "Australia/Sydney",
    ];

    // Ids that name a directory of desktop's zoneinfo, which it cannot read as a zone.
    private static readonly string[] DirectoryIds = ["America/", "America", "Etc"];

    private static void Lookup(StringBuilder text)
    {
        LookupLines(text, LookupIds);
        text.Append("null ").Append(Try(() => TimeZoneInfo.FindSystemTimeZoneById(null!).Id)).Append(' ')
            .Append(Try(() => TimeZoneInfo.TryFindSystemTimeZoneById(null!, out _).ToString())).Append('\n');
        text.Append("same ")
            .Append(ReferenceEquals(TimeZoneInfo.FindSystemTimeZoneById("America/New_York"),
                TimeZoneInfo.FindSystemTimeZoneById("America/New_York"))).Append(' ')
            .Append(ReferenceEquals(TimeZoneInfo.FindSystemTimeZoneById("UTC"), TimeZoneInfo.Utc)).Append(' ')
            .Append(ReferenceEquals(TimeZoneInfo.FindSystemTimeZoneById("Etc/UTC"), TimeZoneInfo.Utc)).Append(' ')
            .Append(TimeZoneInfo.FindSystemTimeZoneById("Etc/UTC").Equals(TimeZoneInfo.Utc)).Append(' ')
            .Append(ReferenceEquals(TimeZoneInfo.FindSystemTimeZoneById(TimeZoneInfo.Local.Id), TimeZoneInfo.Local))
            .Append(' ')
            .Append(TimeZoneInfo.FindSystemTimeZoneById(TimeZoneInfo.Local.Id).Equals(TimeZoneInfo.Local)).Append(' ')
            .Append(ReferenceEquals(TimeZoneInfo.FindSystemTimeZoneById("america/new_york"),
                TimeZoneInfo.FindSystemTimeZoneById("America/New_York")))
            .Append('\n');
    }

    private static void DirectoryLookup(StringBuilder text) => LookupLines(text, DirectoryIds);

    private static void LookupLines(StringBuilder text, string[] ids)
    {
        foreach (var id in ids)
        {
            var shown = id.Replace("\0", "\\0");
            text.Append('[').Append(shown).Append("] ")
                .Append(Try(() => Describe(TimeZoneInfo.FindSystemTimeZoneById(id)))).Append(" try ")
                .Append(Try(() =>
                {
                    var found = TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zone);
                    return found + " " + (zone == null ? "null" : zone.Id);
                }))
                .Append('\n');
        }
    }

    private static void SystemZones(StringBuilder text)
    {
        var zones = TimeZoneInfo.GetSystemTimeZones();
        text.Append("count ").Append(zones.Count).Append('\n');
        foreach (var zone in zones)
        {
            text.Append(Describe(zone)).Append(' ')
                .Append(ReferenceEquals(zone, TimeZoneInfo.FindSystemTimeZoneById(zone.Id))).Append('\n');
        }
        var unsorted = TimeZoneInfo.GetSystemTimeZones(skipSorting: true);
        var ids = new List<string>();
        foreach (var zone in unsorted)
        {
            ids.Add(zone.Id);
        }
        ids.Sort(StringComparer.Ordinal);
        text.Append("unsorted ").Append(unsorted.Count).Append(' ').Append(string.Join(",", ids)).Append('\n');
        text.Append("again ").Append(ReferenceEquals(zones[0], TimeZoneInfo.GetSystemTimeZones()[0])).Append(' ')
            .Append(ReferenceEquals(zones, TimeZoneInfo.GetSystemTimeZones())).Append('\n');
    }

    private static void Rules(StringBuilder text)
    {
        foreach (var id in Zones)
        {
            var zone = TimeZoneInfo.FindSystemTimeZoneById(id);
            var rules = zone.GetAdjustmentRules();
            text.Append(id).Append(" rules ").Append(rules.Length).Append(' ')
                .Append(ReferenceEquals(rules, zone.GetAdjustmentRules())).Append('\n');
            for (var index = 0; index < rules.Length; index++)
            {
                if (rules.Length > 14 && index >= 4 && index < rules.Length - 10)
                {
                    continue;
                }
                text.Append(id).Append(" #").Append(index).Append(' ').Append(Rule(rules[index])).Append('\n');
            }
        }
        var newYork = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
        var melbourne = TimeZoneInfo.FindSystemTimeZoneById("Australia/Melbourne");
        var kolkata = TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata");
        text.Append("same ").Append(newYork.HasSameRules(newYork)).Append(' ').Append(newYork.HasSameRules(melbourne))
            .Append(' ').Append(kolkata.HasSameRules(TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata"))).Append(' ')
            .Append(TimeZoneInfo.Utc.HasSameRules(TimeZoneInfo.FindSystemTimeZoneById("Etc/GMT+5"))).Append(' ')
            .Append(Try(() => newYork.HasSameRules(null!).ToString())).Append(' ')
            .Append(newYork.Equals(melbourne)).Append(' ').Append(newYork.Equals((object)newYork)).Append(' ')
            .Append(newYork.Equals((TimeZoneInfo)null)).Append(' ').Append(newYork.Equals("America/New_York"))
            .Append(' ')
            .Append(newYork.GetHashCode() == TimeZoneInfo.FindSystemTimeZoneById("America/New_York").GetHashCode())
            .Append('\n');
    }

    private static string Rule(TimeZoneInfo.AdjustmentRule rule) =>
        D(rule.DateStart) + " " + D(rule.DateEnd) + " " + S(rule.DaylightDelta) + " " + S(rule.BaseUtcOffsetDelta) +
        " [" + Transition(rule.DaylightTransitionStart) + "] [" + Transition(rule.DaylightTransitionEnd) + "] " +
        rule.GetHashCode().ToString(CultureInfo.InvariantCulture);

    private static string Transition(TimeZoneInfo.TransitionTime time) =>
        time.IsFixedDateRule + " " + D(time.TimeOfDay) + " " + time.Month.ToString(CultureInfo.InvariantCulture) +
        " " + time.Week.ToString(CultureInfo.InvariantCulture) + " " + time.Day.ToString(CultureInfo.InvariantCulture) +
        " " + time.DayOfWeek + " " + time.GetHashCode().ToString(CultureInfo.InvariantCulture);

    private static TimeZoneInfo.TransitionTime Floating(int hour, int month, int week, DayOfWeek day) =>
        TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1, 1, 1, hour, 0, 0), month, week, day);

    private static TimeZoneInfo.TransitionTime Fixed(int hour, int month, int day) =>
        TimeZoneInfo.TransitionTime.CreateFixedDateRule(new DateTime(1, 1, 1, hour, 0, 0), month, day);

    // A custom zone from a system zone's GetAdjustmentRules; desktop .NET rejects most zones' rules as overlapping.
    private static TimeZoneInfo FromSystemRules(string id)
    {
        var system = TimeZoneInfo.FindSystemTimeZoneById(id);
        return TimeZoneInfo.CreateCustomTimeZone("Custom/From/" + id, system.BaseUtcOffset, "Y", "Y standard",
            "Y daylight", system.GetAdjustmentRules());
    }

    private static IEnumerable<(string Name, Func<TimeZoneInfo> Create)> CustomCases()
    {
        yield return ("plain", () => TimeZoneInfo.CreateCustomTimeZone("Custom/Plain", new TimeSpan(5, 30, 0),
            "Plain display", "Plain standard"));
        yield return ("utcid", () => TimeZoneInfo.CreateCustomTimeZone("UTC", TimeSpan.Zero, "U", "U"));
        yield return ("ianaid", () => TimeZoneInfo.CreateCustomTimeZone("America/New_York", TimeSpan.FromHours(-5),
            "NY", "NY standard"));
        yield return ("us", () => TimeZoneInfo.CreateCustomTimeZone("Custom/US", TimeSpan.FromHours(-5), "US",
            "US standard", "US daylight",
            [
                TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(new DateTime(1987, 1, 1), new DateTime(2006, 12, 31),
                    TimeSpan.FromHours(1), Floating(2, 4, 1, DayOfWeek.Sunday), Floating(2, 10, 5, DayOfWeek.Sunday)),
                TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(new DateTime(2007, 1, 1), DateTime.MaxValue.Date,
                    TimeSpan.FromHours(1), Floating(2, 3, 2, DayOfWeek.Sunday), Floating(2, 11, 1, DayOfWeek.Sunday)),
            ]));
        yield return ("south", () => TimeZoneInfo.CreateCustomTimeZone("Custom/South", TimeSpan.FromHours(10), "S",
            "S standard", "S daylight",
            [
                TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(DateTime.MinValue.Date, DateTime.MaxValue.Date,
                    TimeSpan.FromHours(1), Floating(2, 10, 1, DayOfWeek.Sunday), Floating(3, 4, 1, DayOfWeek.Sunday)),
            ]));
        yield return ("fixed", () => TimeZoneInfo.CreateCustomTimeZone("Custom/Fixed", TimeSpan.FromHours(3.5), "F",
            "F standard", "F daylight",
            [
                TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(new DateTime(2000, 1, 1), new DateTime(2030, 12, 31),
                    TimeSpan.FromMinutes(30), Fixed(0, 3, 21), Fixed(0, 9, 21)),
            ]));
        yield return ("delta", () => TimeZoneInfo.CreateCustomTimeZone("Custom/Delta", TimeSpan.FromHours(2), "D",
            "D standard", "D daylight",
            [
                TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(new DateTime(2000, 1, 1), new DateTime(2019, 12, 31),
                    TimeSpan.FromHours(1), Floating(3, 3, 5, DayOfWeek.Sunday), Floating(4, 10, 5, DayOfWeek.Sunday),
                    TimeSpan.FromHours(1)),
                TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(new DateTime(2020, 1, 1), new DateTime(2039, 12, 31),
                    TimeSpan.FromHours(1), Floating(3, 3, 5, DayOfWeek.Sunday), Floating(4, 10, 5, DayOfWeek.Sunday)),
            ]));
        yield return ("disabled", () => TimeZoneInfo.CreateCustomTimeZone("Custom/Disabled", TimeSpan.FromHours(-5),
            "X", "X standard", "X daylight",
            [
                TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(new DateTime(2007, 1, 1), DateTime.MaxValue.Date,
                    TimeSpan.FromHours(1), Floating(2, 3, 2, DayOfWeek.Sunday), Floating(2, 11, 1, DayOfWeek.Sunday)),
            ], disableDaylightSavingTime: true));
        yield return ("midyear", () => TimeZoneInfo.CreateCustomTimeZone("Custom/MidYear", TimeSpan.FromHours(-5),
            "M", "M standard", "M daylight",
            [
                TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(new DateTime(2010, 6, 15), new DateTime(2011, 3, 10),
                    TimeSpan.FromHours(1), Floating(2, 3, 2, DayOfWeek.Sunday), Floating(2, 11, 1, DayOfWeek.Sunday)),
            ]));
        yield return ("split", () => TimeZoneInfo.CreateCustomTimeZone("Custom/Split", TimeSpan.FromHours(1), "P",
            "P standard", "P daylight",
            [
                TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(new DateTime(2000, 1, 1), new DateTime(2010, 6, 30),
                    TimeSpan.FromHours(1), Floating(2, 3, 5, DayOfWeek.Sunday), Floating(3, 10, 5, DayOfWeek.Sunday)),
                TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(new DateTime(2010, 7, 1), new DateTime(2030, 12, 31),
                    TimeSpan.FromHours(1), Floating(2, 4, 1, DayOfWeek.Sunday), Floating(3, 9, 5, DayOfWeek.Sunday)),
            ]));
        yield return ("utckind", () => TimeZoneInfo.CreateCustomTimeZone("Custom/UtcKind", TimeSpan.FromHours(-5), "K",
            "K standard", "K daylight",
            [
                TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                    new DateTime(2030, 12, 31, 0, 0, 0, DateTimeKind.Utc), TimeSpan.FromHours(1),
                    Floating(2, 3, 2, DayOfWeek.Sunday), Floating(2, 11, 1, DayOfWeek.Sunday)),
            ]));
        yield return ("fromsystem", () => FromSystemRules("America/New_York"));
        yield return ("nullid", () => TimeZoneInfo.CreateCustomTimeZone(null!, TimeSpan.Zero, "N", "N"));
        yield return ("emptyid", () => TimeZoneInfo.CreateCustomTimeZone("", TimeSpan.Zero, "N", "N"));
        yield return ("range", () => TimeZoneInfo.CreateCustomTimeZone("Custom/Range", TimeSpan.FromHours(15), "N",
            "N"));
        yield return ("seconds", () => TimeZoneInfo.CreateCustomTimeZone("Custom/Seconds", new TimeSpan(1, 0, 30), "N",
            "N"));
        yield return ("overlap", () => TimeZoneInfo.CreateCustomTimeZone("Custom/Overlap", TimeSpan.Zero, "O", "O",
            "O",
            [
                TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(new DateTime(2000, 1, 1), new DateTime(2010, 12, 31),
                    TimeSpan.FromHours(1), Fixed(1, 3, 1), Fixed(1, 10, 1)),
                TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(new DateTime(2010, 1, 1), new DateTime(2020, 12, 31),
                    TimeSpan.FromHours(1), Fixed(1, 3, 1), Fixed(1, 10, 1)),
            ]));
        yield return ("order", () => TimeZoneInfo.CreateCustomTimeZone("Custom/Order", TimeSpan.Zero, "O", "O", "O",
            [
                TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(new DateTime(2011, 1, 1), new DateTime(2020, 12, 31),
                    TimeSpan.FromHours(1), Fixed(1, 3, 1), Fixed(1, 10, 1)),
                TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(new DateTime(2000, 1, 1), new DateTime(2010, 12, 31),
                    TimeSpan.FromHours(1), Fixed(1, 3, 1), Fixed(1, 10, 1)),
            ]));
        yield return ("nullrule", () => TimeZoneInfo.CreateCustomTimeZone("Custom/NullRule", TimeSpan.Zero, "O", "O",
            "O", [null!]));
        yield return ("toowide", () => TimeZoneInfo.CreateCustomTimeZone("Custom/TooWide", TimeSpan.FromHours(13),
            "W", "W", "W",
            [
                TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(new DateTime(2000, 1, 1), new DateTime(2010, 12, 31),
                    TimeSpan.FromHours(2), Fixed(1, 3, 1), Fixed(1, 10, 1)),
            ]));
    }

    // Custom zones that need desktop .NET's year-by-year transition cache, which keeps the UTC year's and the local
    // year's transitions apart: rules in one year with different BaseUtcOffsetDelta (the standard offset converting a
    // local time in a gap comes from the rule by date), the year-start and year-end marker rules a southern system
    // zone's GetAdjustmentRules returns (local midnight on January 1), and DateTime.MinValue and DateTime.MaxValue in
    // zones west of UTC.
    private static IEnumerable<(string Name, Func<TimeZoneInfo> Create)> CustomCasesOverTransitionYears()
    {
        yield return ("deltas", () => TimeZoneInfo.CreateCustomTimeZone("Custom/Deltas", TimeSpan.FromHours(3), "D",
            "D standard", "D daylight",
            [
                TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(new DateTime(2000, 1, 1), new DateTime(2011, 3, 26),
                    TimeSpan.FromHours(1), Floating(2, 3, 5, DayOfWeek.Sunday), Floating(3, 10, 5, DayOfWeek.Sunday),
                    TimeSpan.Zero),
                TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(new DateTime(2011, 3, 27), new DateTime(2014, 10, 25),
                    TimeSpan.Zero, Floating(2, 3, 5, DayOfWeek.Sunday), Floating(3, 10, 5, DayOfWeek.Sunday),
                    TimeSpan.FromHours(1)),
                TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(new DateTime(2014, 10, 26), new DateTime(2030, 12, 31),
                    TimeSpan.FromHours(1), Floating(2, 3, 5, DayOfWeek.Sunday), Floating(3, 10, 5, DayOfWeek.Sunday),
                    TimeSpan.Zero),
            ]));
        yield return ("frommelbourne", () => FromSystemRules("Australia/Melbourne"));
        yield return ("fromphoenix", () => FromSystemRules("America/Phoenix"));
        yield return ("southwest", () => TimeZoneInfo.CreateCustomTimeZone("Custom/SouthWest", TimeSpan.FromHours(-3),
            "W", "W standard", "W daylight",
            [
                TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(DateTime.MinValue.Date, DateTime.MaxValue.Date,
                    TimeSpan.FromHours(1), Floating(2, 10, 1, DayOfWeek.Sunday), Floating(2, 2, 3, DayOfWeek.Sunday)),
            ]));
        yield return ("basedelta", () => TimeZoneInfo.CreateCustomTimeZone("Custom/BaseDelta", TimeSpan.FromHours(-7),
            "B", "B standard", "B daylight",
            [
                TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(DateTime.MinValue.Date, new DateTime(1883, 11, 18),
                    TimeSpan.Zero, Fixed(0, 1, 1), Fixed(0, 1, 2), new TimeSpan(0, -28, 0)),
            ]));
    }

    private static void CustomZones(StringBuilder text, IEnumerable<(string Name, Func<TimeZoneInfo> Create)> cases)
    {
        foreach (var (name, create) in cases)
        {
            TimeZoneInfo zone;
            try
            {
                zone = create();
            }
            catch (Exception exception)
            {
                text.Append(name).Append(" throws ").Append(Name(exception)).Append('\n');
                continue;
            }
            text.Append(name).Append(' ').Append(Describe(zone)).Append(' ')
                .Append(zone.GetAdjustmentRules().Length).Append('\n');
            foreach (var rule in zone.GetAdjustmentRules())
            {
                text.Append(name).Append(" rule ").Append(Rule(rule)).Append('\n');
            }
            foreach (var year in new[] { 1990, 2005, 2010, 2011, 2014, 2024, 2045 })
            {
                var previous = new UtcState(TimeSpan.MinValue, false);
                var instant = new DateTime(year, 1, 1, 0, 0, 0, DateTimeKind.Utc);
                var end = instant.AddYears(1);
                for (; instant < end; instant = instant.AddMinutes(30))
                {
                    var state = new UtcState(zone.GetUtcOffset(instant), zone.IsDaylightSavingTime(instant));
                    var converted = TimeZoneInfo.ConvertTimeFromUtc(instant, zone);
                    if (state != previous)
                    {
                        text.Append(name).Append(" utc ").Append(D(instant)).Append(' ').Append(state).Append(' ')
                            .Append(D(converted)).Append('\n');
                        previous = state;
                    }
                }
                var previousLocal = new LocalState(TimeSpan.MinValue, false, false, false);
                var local = new DateTime(year, 1, 1, 0, 0, 0);
                var localEnd = local.AddYears(1);
                for (; local < localEnd; local = local.AddMinutes(30))
                {
                    var at = local;
                    var state = LocalState.Of(zone, at);
                    if (state != previousLocal)
                    {
                        text.Append(name).Append(" local ").Append(D(at)).Append(' ').Append(state).Append(' ')
                            .Append(Try(() => D(TimeZoneInfo.ConvertTimeToUtc(at, zone)))).Append(' ')
                            .Append(Try(() => Offsets(zone.GetAmbiguousTimeOffsets(at)))).Append('\n');
                        previousLocal = state;
                    }
                }
            }
            foreach (var instant in GridInstants())
            {
                var local = DateTime.SpecifyKind(instant, DateTimeKind.Unspecified);
                text.Append(name).Append(" grid ").Append(D(instant)).Append(' ')
                    .Append(Try(() => S(zone.GetUtcOffset(instant)) + " " + zone.IsDaylightSavingTime(instant) + " " +
                        D(TimeZoneInfo.ConvertTimeFromUtc(instant, zone))))
                    .Append(" local ")
                    .Append(Try(() => LocalState.Of(zone, local) + " " + D(TimeZoneInfo.ConvertTimeToUtc(local, zone))))
                    .Append('\n');
            }
            text.Append(name).Append(" equality ").Append(zone.Equals(zone)).Append(' ')
                .Append(Try(() => zone.HasSameRules(TimeZoneInfo.FindSystemTimeZoneById("America/New_York"))
                    .ToString()))
                .Append('\n');
        }
    }

    // The first and last two days DateTime holds, every 15 minutes, as UTC instants and as local times: the footer's
    // rule ends with year 9999 and the base offset follows it, and offsets west of UTC reach before DateTime.MinValue;
    // with the conversions and ambiguous offsets at each change and at the range's ends.
    private static void EdgesOfTime(StringBuilder text)
    {
        foreach (var id in Zones)
        {
            var zone = TimeZoneInfo.FindSystemTimeZoneById(id);
            foreach (var start in new[] { DateTime.MinValue, DateTime.MaxValue.Date.AddDays(-1) })
            {
                var previous = new UtcState(TimeSpan.MinValue, false);
                var previousLocal = new LocalState(TimeSpan.MinValue, false, false, false);
                for (var step = 0; step < 2 * 24 * 4; step++)
                {
                    var utc = DateTime.SpecifyKind(start.AddMinutes(15 * step), DateTimeKind.Utc);
                    var state = new UtcState(zone.GetUtcOffset(utc), zone.IsDaylightSavingTime(utc));
                    if (state != previous)
                    {
                        text.Append(id).Append(" edge utc ").Append(D(utc)).Append(' ').Append(state).Append(' ')
                            .Append(Try(() => D(TimeZoneInfo.ConvertTimeFromUtc(utc, zone)))).Append('\n');
                        previous = state;
                    }
                    var local = DateTime.SpecifyKind(utc, DateTimeKind.Unspecified);
                    var localState = LocalState.Of(zone, local);
                    if (localState != previousLocal)
                    {
                        text.Append(id).Append(" edge local ").Append(D(local)).Append(' ').Append(localState)
                            .Append(' ')
                            .Append(Try(() => D(TimeZoneInfo.ConvertTimeToUtc(local, zone)))).Append(' ')
                            .Append(Try(() => Offsets(zone.GetAmbiguousTimeOffsets(local)))).Append('\n');
                        previousLocal = localState;
                    }
                }
            }
            foreach (var at in new[]
            {
                DateTime.MinValue, DateTime.MinValue.AddHours(13), DateTime.MaxValue.AddHours(-13), DateTime.MaxValue,
            })
            {
                var utc = DateTime.SpecifyKind(at, DateTimeKind.Utc);
                var local = DateTime.SpecifyKind(at, DateTimeKind.Unspecified);
                text.Append(id).Append(" end ").Append(D(utc)).Append(' ')
                    .Append(Try(() => D(TimeZoneInfo.ConvertTimeFromUtc(utc, zone)))).Append(' ')
                    .Append(Try(() => D(TimeZoneInfo.ConvertTimeToUtc(local, zone)))).Append(' ')
                    .Append(Try(() => D(TimeZoneInfo.ConvertTime(local, zone, TimeZoneInfo.Utc)))).Append(' ')
                    .Append(Try(() => O(TimeZoneInfo.ConvertTime(new DateTimeOffset(utc), zone)))).Append(' ')
                    .Append(Try(() => S(zone.GetUtcOffset(new DateTimeOffset(utc))) + " " +
                        zone.IsAmbiguousTime(new DateTimeOffset(utc)))).Append(' ')
                    .Append(Try(() => Offsets(zone.GetAmbiguousTimeOffsets(new DateTimeOffset(utc)))))
                    .Append('\n');
            }
        }
    }

    private static void RuleApis(StringBuilder text)
    {
        var cases = new (string Name, Func<string> Run)[]
        {
            ("fixed", () => Transition(Fixed(2, 3, 15))),
            ("fixed-ms", () => Transition(TimeZoneInfo.TransitionTime.CreateFixedDateRule(
                new DateTime(1, 1, 1, 2, 30, 15, 500), 3, 15))),
            ("fixed-ticks", () => Transition(TimeZoneInfo.TransitionTime.CreateFixedDateRule(
                new DateTime(1, 1, 1, 2, 0, 0).AddTicks(1), 3, 15))),
            ("fixed-date", () => Transition(TimeZoneInfo.TransitionTime.CreateFixedDateRule(
                new DateTime(2000, 1, 1, 2, 0, 0), 3, 15))),
            ("fixed-utc", () => Transition(TimeZoneInfo.TransitionTime.CreateFixedDateRule(
                new DateTime(1, 1, 1, 2, 0, 0, DateTimeKind.Utc), 3, 15))),
            ("fixed-month0", () => Transition(Fixed(2, 0, 15))),
            ("fixed-month13", () => Transition(Fixed(2, 13, 15))),
            ("fixed-day0", () => Transition(Fixed(2, 3, 0))),
            ("fixed-day32", () => Transition(Fixed(2, 3, 32))),
            ("fixed-feb31", () => Transition(Fixed(2, 2, 31))),
            ("floating", () => Transition(Floating(2, 3, 2, DayOfWeek.Sunday))),
            ("floating-week0", () => Transition(Floating(2, 3, 0, DayOfWeek.Sunday))),
            ("floating-week6", () => Transition(Floating(2, 3, 6, DayOfWeek.Sunday))),
            ("floating-dow7", () => Transition(Floating(2, 3, 1, (DayOfWeek)7))),
            ("default", () => Transition(default)),
            ("equal", () => (Fixed(2, 3, 15) == Fixed(2, 3, 15)) + " " + (Fixed(2, 3, 15) != Fixed(2, 3, 16)) + " " +
                Fixed(2, 3, 15).Equals((object)Fixed(2, 3, 15)) + " " + Fixed(2, 3, 15).Equals("x") + " " +
                (Fixed(2, 3, 1) == Floating(2, 3, 1, DayOfWeek.Sunday)) + " " +
                Floating(2, 3, 1, DayOfWeek.Sunday).Equals(Floating(2, 3, 1, DayOfWeek.Monday))),
            ("rule", () => Rule(TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(new DateTime(2000, 1, 1),
                new DateTime(2010, 12, 31), TimeSpan.FromHours(1), Fixed(2, 3, 15), Fixed(2, 10, 15)))),
            ("rule-delta", () => Rule(TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(new DateTime(2000, 1, 1),
                new DateTime(2010, 12, 31), TimeSpan.FromHours(1), Fixed(2, 3, 15), Fixed(2, 10, 15),
                TimeSpan.FromMinutes(30)))),
            ("rule-utc", () => Rule(TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(
                new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc), new DateTime(2010, 12, 31, 0, 0, 0,
                DateTimeKind.Utc), TimeSpan.FromHours(1), Fixed(2, 3, 15), Fixed(2, 10, 15)))),
            ("rule-local", () => Rule(TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(
                new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Local), new DateTime(2010, 12, 31),
                TimeSpan.FromHours(1), Fixed(2, 3, 15), Fixed(2, 10, 15)))),
            ("rule-order", () => Rule(TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(new DateTime(2010, 1, 1),
                new DateTime(2000, 12, 31), TimeSpan.FromHours(1), Fixed(2, 3, 15), Fixed(2, 10, 15)))),
            ("rule-time", () => Rule(TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(new DateTime(2000, 1, 1, 5, 0, 0),
                new DateTime(2010, 12, 31), TimeSpan.FromHours(1), Fixed(2, 3, 15), Fixed(2, 10, 15)))),
            ("rule-same", () => Rule(TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(new DateTime(2000, 1, 1),
                new DateTime(2010, 12, 31), TimeSpan.FromHours(1), Fixed(2, 3, 15), Fixed(2, 3, 15)))),
            ("rule-seconds", () => Rule(TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(new DateTime(2000, 1, 1),
                new DateTime(2010, 12, 31), new TimeSpan(1, 0, 30), Fixed(2, 3, 15), Fixed(2, 10, 15)))),
            ("rule-wide", () => Rule(TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(new DateTime(2000, 1, 1),
                new DateTime(2010, 12, 31), TimeSpan.FromHours(15), Fixed(2, 3, 15), Fixed(2, 10, 15)))),
            ("rule-equal", () =>
            {
                var first = TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(new DateTime(2000, 1, 1),
                    new DateTime(2010, 12, 31), TimeSpan.FromHours(1), Fixed(2, 3, 15), Fixed(2, 10, 15));
                var second = TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(new DateTime(2000, 1, 1),
                    new DateTime(2010, 12, 31), TimeSpan.FromHours(1), Fixed(2, 3, 15), Fixed(2, 10, 15));
                var third = TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(new DateTime(2000, 1, 1),
                    new DateTime(2010, 12, 31), TimeSpan.FromHours(1), Fixed(2, 3, 15), Fixed(2, 10, 15),
                    TimeSpan.FromHours(1));
                return first.Equals(second) + " " + first.Equals(third) + " " + first.Equals((object)second) + " " +
                    first.Equals(null) + " " + (first.GetHashCode() == second.GetHashCode());
            }),
        };
        foreach (var (name, run) in cases)
        {
            text.Append(name).Append(' ').Append(Try(run)).Append('\n');
        }
    }

    private static void LocalZone(StringBuilder text)
    {
        var local = TimeZoneInfo.Local;
        text.Append("local ").Append(Describe(local)).Append(' ').Append(ReferenceEquals(local, TimeZoneInfo.Local))
            .Append(' ').Append(local.GetAdjustmentRules().Length).Append('\n');
        text.Append("find ").Append(Try(() =>
        {
            var found = TimeZoneInfo.FindSystemTimeZoneById(local.Id);
            return found.Id + " " + ReferenceEquals(found, local) + " " + found.Equals(local) + " " +
                found.HasSameRules(local);
        })).Append('\n');
        var localKind = new DateTime(2024, 7, 15, 12, 0, 0, DateTimeKind.Local);
        var unspecified = new DateTime(2024, 7, 15, 12, 0, 0);
        var utc = new DateTime(2024, 7, 15, 12, 0, 0, DateTimeKind.Utc);
        text.Append("offsets ").Append(S(local.GetUtcOffset(localKind))).Append(' ')
            .Append(S(local.GetUtcOffset(unspecified))).Append(' ').Append(S(local.GetUtcOffset(utc))).Append(' ')
            .Append(local.IsDaylightSavingTime(localKind)).Append(' ').Append(local.IsInvalidTime(localKind))
            .Append(' ').Append(local.IsAmbiguousTime(localKind)).Append(' ')
            .Append(S(TimeZoneInfo.Utc.GetUtcOffset(localKind))).Append(' ')
            .Append(TimeZoneInfo.Utc.IsInvalidTime(localKind)).Append('\n');
        var before = TimeZoneInfo.Local;
        var beforeTime = DateTime.SpecifyKind(unspecified, DateTimeKind.Local);
        TimeZoneInfo.ClearCachedData();
        var after = TimeZoneInfo.Local;
        text.Append("clear ").Append(ReferenceEquals(before, after)).Append(' ').Append(before.Equals(after))
            .Append(' ').Append(Try(() => D(TimeZoneInfo.ConvertTime(beforeTime, before, TimeZoneInfo.Utc))))
            .Append(' ').Append(Try(() => D(TimeZoneInfo.ConvertTime(beforeTime, after, TimeZoneInfo.Utc))))
            .Append(' ').Append(Try(() => S(before.GetUtcOffset(beforeTime)))).Append(' ')
            .Append(ReferenceEquals(TimeZoneInfo.Utc, TimeZoneInfo.FindSystemTimeZoneById("UTC"))).Append('\n');
    }

    private static void Serialization(StringBuilder text)
    {
        foreach (var id in Zones)
        {
            var zone = TimeZoneInfo.FindSystemTimeZoneById(id);
            string serialized;
            try
            {
                serialized = zone.ToSerializedString();
            }
            catch (Exception exception)
            {
                text.Append(id).Append(" throws ").Append(Name(exception)).Append('\n');
                continue;
            }
            text.Append(id).Append(' ').Append(serialized.Length).Append(' ')
                .Append(serialized.Length > 600 ? serialized.Substring(0, 300) + " ... " +
                    serialized.Substring(serialized.Length - 300) : serialized)
                .Append('\n');
            text.Append(id).Append(" round ").Append(Try(() =>
            {
                var copy = TimeZoneInfo.FromSerializedString(serialized);
                var same = true;
                foreach (var instant in GridInstants())
                {
                    same &= copy.GetUtcOffset(instant) == zone.GetUtcOffset(instant);
                }
                return Describe(copy) + " " + copy.HasSameRules(zone) + " " + copy.Equals(zone) + " " + same + " " +
                    (copy.ToSerializedString() == serialized);
            })).Append('\n');
        }
        foreach (var bad in new[] { "", "garbage", "UTC;0;UTC;UTC;UTC;;", "A;60;B;C;D;[01:01:2000;01:01:2001;60;];",
            "A;60;B;C;D;;extra" })
        {
            text.Append('[').Append(bad).Append("] ").Append(Try(() => Describe(TimeZoneInfo.FromSerializedString(bad))))
                .Append('\n');
        }
        text.Append("null ").Append(Try(() => TimeZoneInfo.FromSerializedString(null!).Id)).Append('\n');
        foreach (var (name, create) in CustomCases())
        {
            TimeZoneInfo zone;
            try
            {
                zone = create();
            }
            catch (Exception)
            {
                continue;
            }
            text.Append(name).Append(" serialized ").Append(Try(() => zone.ToSerializedString())).Append('\n');
            text.Append(name).Append(" round ").Append(Try(() =>
            {
                var copy = TimeZoneInfo.FromSerializedString(zone.ToSerializedString());
                return Describe(copy) + " " + copy.HasSameRules(zone) + " " + copy.Equals(zone);
            })).Append('\n');
        }
        Message(text, "serialized", () => TimeZoneInfo.FromSerializedString("garbage"), innerException: true);
    }

    private static void IdConversion(StringBuilder text)
    {
        foreach (var id in new[] { "America/New_York", "Australia/Melbourne", "UTC", "Etc/UTC", "Not/AZone" })
        {
            text.Append(id).Append(' ').Append(Try(() =>
                TimeZoneInfo.TryConvertIanaIdToWindowsId(id, out var windows) + " " + (windows ?? "null")))
                .Append('\n');
        }
        foreach (var (id, region) in new (string, string)[]
        {
            ("Eastern Standard Time", null), ("Eastern Standard Time", "CA"), ("AUS Eastern Standard Time", null),
            ("UTC", null), ("Not A Zone", null),
        })
        {
            text.Append(id).Append(' ').Append(region ?? "-").Append(' ').Append(Try(() =>
                (region == null
                    ? TimeZoneInfo.TryConvertWindowsIdToIanaId(id, out var iana)
                    : TimeZoneInfo.TryConvertWindowsIdToIanaId(id, region, out iana)) + " " + (iana ?? "null")))
                .Append('\n');
        }
        text.Append("null ").Append(Try(() => TimeZoneInfo.TryConvertIanaIdToWindowsId(null!, out _).ToString()))
            .Append(' ').Append(Try(() => TimeZoneInfo.TryConvertWindowsIdToIanaId(null!, out _).ToString()))
            .Append('\n');
    }

    private static void Messages(StringBuilder text)
    {
        var newYork = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
        var cases = new (string Name, Action Run)[]
        {
            ("notfound", () => TimeZoneInfo.FindSystemTimeZoneById("Pacific/Not_A_Zone")),
            ("invalidtime", () => TimeZoneInfo.ConvertTime(new DateTime(2024, 3, 10, 2, 30, 0), newYork,
                TimeZoneInfo.Utc)),
            ("kind", () => TimeZoneInfo.ConvertTime(new DateTime(2024, 3, 10, 2, 30, 0, DateTimeKind.Utc), newYork,
                TimeZoneInfo.Utc)),
            ("notambiguous", () => newYork.GetAmbiguousTimeOffsets(new DateTime(2024, 6, 1))),
            ("fixedrule", () => Fixed(2, 13, 1)),
            ("rule", () => TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(new DateTime(2010, 1, 1),
                new DateTime(2000, 12, 31), TimeSpan.FromHours(1), Fixed(2, 3, 15), Fixed(2, 10, 15))),
            ("custom", () => TimeZoneInfo.CreateCustomTimeZone("Custom/Range", TimeSpan.FromHours(15), "N", "N")),
        };
        foreach (var (name, run) in cases)
        {
            Message(text, name, run, innerException: name != "notfound");
        }
    }

    // Ids desktop .NET cannot read as a zone's file: missing in an existing directory or under a missing one, a
    // directory, not a file name, or rooted. Each lookup's exception and its inner exception.
    private static readonly string[] UnreadableIds =
    [
        "Pacific/Not_A_Zone", "Not_A_Zone", "Not_A_Region/Not_A_Zone", "Not_A_Region/", "America/", "America",
        "../etc/passwd", "/America/New_York", "America/New_York ",
    ];

    private static void MissingZoneInnerException(StringBuilder text)
    {
        foreach (var id in UnreadableIds)
        {
            text.Append('[').Append(id).Append("] ");
            try
            {
                TimeZoneInfo.FindSystemTimeZoneById(id);
                text.Append("no exception");
            }
            catch (Exception exception)
            {
                text.Append(Name(exception)).Append(" inner ")
                    .Append(exception.InnerException == null ? "none" : Name(exception.InnerException));
            }
            text.Append('\n');
        }
    }

    private static void Message(StringBuilder text, string name, Action run, bool innerException)
    {
        try
        {
            run();
            text.Append(name).Append(" no exception\n");
        }
        catch (Exception exception)
        {
            text.Append(name).Append(' ').Append(Name(exception)).Append(": ")
                .Append(exception.Message).Append(" | ")
                .Append(exception is ArgumentException argument ? argument.ParamName ?? "null" : "-")
                .Append(" | ")
                .Append(!innerException ? "-" :
                    exception.InnerException == null ? "no inner" : Name(exception.InnerException))
                .Append('\n');
        }
    }

    private static void LegacyTimeZone(StringBuilder text)
    {
        var current = TimeZone.CurrentTimeZone;
        text.Append(current.StandardName).Append(" | ").Append(current.DaylightName).Append('\n');
        foreach (var instant in new[]
        {
            new DateTime(2024, 1, 15, 12, 0, 0), new DateTime(2024, 7, 15, 12, 0, 0),
            new DateTime(2024, 4, 7, 2, 30, 0), new DateTime(2024, 10, 6, 2, 30, 0),
            new DateTime(2024, 1, 15, 12, 0, 0, DateTimeKind.Utc), new DateTime(2024, 7, 15, 12, 0, 0, DateTimeKind.Local),
        })
        {
            text.Append(D(instant)).Append(' ').Append(Try(() => S(current.GetUtcOffset(instant)))).Append(' ')
                .Append(Try(() => current.IsDaylightSavingTime(instant).ToString())).Append(' ')
                .Append(Try(() => D(current.ToLocalTime(instant)))).Append(' ')
                .Append(Try(() => D(current.ToUniversalTime(instant)))).Append('\n');
        }
        foreach (var year in new[] { 1900, 2007, 2024, 2100 })
        {
            text.Append(year).Append(' ').Append(Try(() =>
            {
                var changes = current.GetDaylightChanges(year);
                return D(changes.Start) + " " + D(changes.End) + " " + S(changes.Delta) + " " +
                    TimeZone.IsDaylightSavingTime(new DateTime(year, 1, 15), changes);
            })).Append('\n');
        }
        text.Append("range ").Append(Try(() => current.GetDaylightChanges(0).Start.ToString())).Append('\n');
    }

    private static void LocalDateTimes(StringBuilder text)
    {
        foreach (var (start, count) in new[]
        {
            (new DateTime(2024, 4, 7, 0, 0, 0), 16), (new DateTime(2024, 10, 6, 0, 0, 0), 16),
            (new DateTime(2024, 3, 10, 0, 0, 0), 8), (new DateTime(2100, 4, 4, 0, 0, 0), 12),
        })
        {
            for (var index = 0; index < count; index++)
            {
                var reading = start.AddMinutes(30 * index);
                var local = DateTime.SpecifyKind(reading, DateTimeKind.Local);
                var utc = DateTime.SpecifyKind(reading, DateTimeKind.Utc);
                text.Append(D(reading)).Append(' ')
                    .Append(Try(() => D(local.ToUniversalTime()))).Append(' ')
                    .Append(Try(() => D(reading.ToUniversalTime()))).Append(' ')
                    .Append(Try(() => D(utc.ToLocalTime()))).Append(' ')
                    .Append(Try(() => D(utc.ToLocalTime().ToUniversalTime()))).Append(' ')
                    .Append(Try(() => O(new DateTimeOffset(local)))).Append(' ')
                    .Append(Try(() => O(new DateTimeOffset(reading)))).Append(' ')
                    .Append(Try(() => O(new DateTimeOffset(utc).ToLocalTime()))).Append(' ')
                    .Append(Try(() => local.ToString("zzz", CultureInfo.InvariantCulture))).Append(' ')
                    .Append(Try(() => D(DateTime.Parse(reading.ToString("yyyy-MM-ddTHH:mm:ss",
                        CultureInfo.InvariantCulture) + "Z", CultureInfo.InvariantCulture))))
                    .Append(' ').Append(Try(() => local.IsDaylightSavingTime().ToString()))
                    .Append(' ').Append(Try(() => local.ToFileTime().ToString(CultureInfo.InvariantCulture)))
                    .Append('\n');
            }
        }
    }

    // A scan's state at an instant, compared without text so a scan allocates only where the state changes.
    private readonly record struct UtcState(TimeSpan Offset, bool Daylight)
    {
        public override string ToString() => S(Offset) + " " + Daylight;
    }

    private readonly record struct LocalState(TimeSpan Offset, bool Daylight, bool Ambiguous, bool Invalid)
    {
        public static LocalState Of(TimeZoneInfo zone, DateTime local) =>
            new(zone.GetUtcOffset(local), zone.IsDaylightSavingTime(local), zone.IsAmbiguousTime(local),
                zone.IsInvalidTime(local));

        public override string ToString() => S(Offset) + " " + Daylight + " " + Ambiguous + " " + Invalid;
    }

    private static void Line(StringBuilder text, string name, Func<string> describe) =>
        text.Append(name).Append(": ").Append(Try(describe)).Append('\n');

    private static string Try(Func<string> run)
    {
        try
        {
            return run();
        }
        catch (Exception exception)
        {
            return "!" + Name(exception);
        }
    }

    // An exception's type by name without asking the runtime for type names, which a NetWasm program may not carry.
    private static string Name(Exception exception) =>
        exception switch
        {
            ArgumentNullException => "System.ArgumentNullException",
            ArgumentOutOfRangeException => "System.ArgumentOutOfRangeException",
            ArgumentException => "System.ArgumentException",
            TimeZoneNotFoundException => "System.TimeZoneNotFoundException",
            InvalidTimeZoneException => "System.InvalidTimeZoneException",
            PlatformNotSupportedException => "System.PlatformNotSupportedException",
            NotSupportedException => "System.NotSupportedException",
            System.Security.SecurityException => "System.Security.SecurityException",
            System.Runtime.Serialization.SerializationException =>
                "System.Runtime.Serialization.SerializationException",
            System.IO.FileNotFoundException => "System.IO.FileNotFoundException",
            System.IO.DirectoryNotFoundException => "System.IO.DirectoryNotFoundException",
            UnauthorizedAccessException => "System.UnauthorizedAccessException",
            InvalidOperationException => "System.InvalidOperationException",
            OverflowException => "System.OverflowException",
            FormatException => "System.FormatException",
            NullReferenceException => "System.NullReferenceException",
            _ => "another exception",
        };

    private static string S(TimeSpan value) => value.ToString("c", CultureInfo.InvariantCulture);

    private static string D(DateTime value) =>
        value.ToString("yyyy-MM-dd'T'HH:mm:ss.fffffff", CultureInfo.InvariantCulture) + "/" + value.Kind;

    private static string O(DateTimeOffset value) =>
        value.ToString("yyyy-MM-dd'T'HH:mm:ss.fffffff", CultureInfo.InvariantCulture) + S(value.Offset);
}
