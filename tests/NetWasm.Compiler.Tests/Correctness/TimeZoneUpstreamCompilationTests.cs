// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness;

// The time zone types re-ported from dotnet/runtime behave as desktop .NET's where the answer does not depend on the
// machine's local zone or time zone data: TimeZone.IsDaylightSavingTime over explicit daylight periods (southern and
// northern hemisphere, the boundaries, and a null period), TransitionTime's and AdjustmentRule's factories, validation
// and equality, and custom zones (their offsets year by year and their serialized strings, including a system zone's
// rules with UTC transition dates as desktop serializes them).
public sealed class TimeZoneUpstreamCompilationTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void TimeZoneBehavesAsDesktop() =>
        runner.Run(new("TimeZoneUpstream", "TimeZoneUpstream", Source, [0, 1, 7, 255])
        {
            ExposesLegacyTrace = false,
            // A custom zone's GetUtcOffset and conversions reach the local time zone (for a DateTime of Local kind)
            // and its WASI reads, as in any application, though these inputs never ask for it.
            PlatformWorld = true,
            Matrix = new(CorpusMatrixProfile.Extended),
        });

    private const string Source = """
        using System;
        using System.Globalization;

        #pragma warning disable CS0618 // TimeZone is obsolete; its static daylight check is what is compared.

        namespace TimeZoneUpstream;

        public static class EntryPoint
        {
            private static int Mix(int hash, int value) => hash * 31 + value;

            private static int Thrown(Func<object?> action)
            {
                try
                {
                    var value = action();
                    return value is null ? 11 : value.GetHashCode() & 0xffff;
                }
                catch (Exception exception)
                {
                    var kind = exception switch
                    {
                        ArgumentNullException => 2,
                        ArgumentOutOfRangeException => 3,
                        ArgumentException => 4,
                        InvalidTimeZoneException => 5,
                        _ => 9,
                    };
                    var hash = 17;
                    foreach (var character in exception.Message) hash = hash * 31 + character;
                    return kind * 1000003 + hash;
                }
            }

            private static int Rules(int input)
            {
                var hash = 29;
                var start = TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1, 1, 1, 2, 0, 0), 3, 2, DayOfWeek.Sunday);
                var end = TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1, 1, 1, 2, 0, 0), 11, 1, DayOfWeek.Sunday);
                var fixedStart = TimeZoneInfo.TransitionTime.CreateFixedDateRule(new DateTime(1, 1, 1, 0, 0, 0), 10, 1 + input % 28);
                hash = Mix(hash, (start == end ? 1 : 0) + (start.Equals(TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1, 1, 1, 2, 0, 0), 3, 2, DayOfWeek.Sunday)) ? 2 : 0) + (fixedStart.IsFixedDateRule ? 4 : 0));
                hash = Mix(hash, start.Month * 1000 + start.Week * 100 + (int)start.DayOfWeek * 10 + fixedStart.Day + start.TimeOfDay.Hour);
                hash = Mix(hash, Thrown(() => TimeZoneInfo.TransitionTime.CreateFixedDateRule(new DateTime(1, 1, 1, 0, 0, 0, DateTimeKind.Utc), 1, 1)));
                hash = Mix(hash, Thrown(() => TimeZoneInfo.TransitionTime.CreateFixedDateRule(new DateTime(1, 1, 1), 13, 1)));
                hash = Mix(hash, Thrown(() => TimeZoneInfo.TransitionTime.CreateFixedDateRule(new DateTime(1, 1, 1), 1, 32)));
                hash = Mix(hash, Thrown(() => TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1, 1, 1), 1, 6, DayOfWeek.Monday)));
                hash = Mix(hash, Thrown(() => TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1, 1, 1), 1, 1, (DayOfWeek)7)));
                hash = Mix(hash, Thrown(() => TimeZoneInfo.TransitionTime.CreateFixedDateRule(new DateTime(1, 1, 1).AddTicks(5), 1, 1)));
                hash = Mix(hash, Thrown(() => TimeZoneInfo.TransitionTime.CreateFixedDateRule(new DateTime(1, 1, 2), 1, 1)));

                var rule = TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(new DateTime(2000, 1, 1), new DateTime(2099, 12, 31), TimeSpan.FromHours(1), start, end);
                hash = Mix(hash, rule.Equals(TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(new DateTime(2000, 1, 1), new DateTime(2099, 12, 31), TimeSpan.FromHours(1), start, end)) ? 1 : 0);
                hash = Mix(hash, (int)rule.DaylightDelta.TotalMinutes + rule.DateStart.Year + rule.DateEnd.Month + (int)rule.BaseUtcOffsetDelta.TotalMinutes);
                hash = Mix(hash, Thrown(() => TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Local), new DateTime(2099, 12, 31), TimeSpan.FromHours(1), start, end)));
                hash = Mix(hash, Thrown(() => TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(new DateTime(2000, 1, 1), new DateTime(2099, 12, 31), TimeSpan.FromHours(1), start, start)));
                hash = Mix(hash, Thrown(() => TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(new DateTime(2099, 1, 1), new DateTime(2000, 12, 31), TimeSpan.FromHours(1), start, end)));
                hash = Mix(hash, Thrown(() => TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(new DateTime(2000, 1, 1), new DateTime(2099, 12, 31), TimeSpan.FromHours(25), start, end)));
                hash = Mix(hash, Thrown(() => TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(new DateTime(2000, 1, 1), new DateTime(2099, 12, 31), TimeSpan.FromSeconds(30), start, end)));
                hash = Mix(hash, Thrown(() => TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(new DateTime(2000, 1, 1, 5, 0, 0), new DateTime(2099, 12, 31), TimeSpan.FromHours(1), start, end)));

                return hash;
            }

            // A southern zone as desktop .NET 11 serializes a system zone (Australia/Melbourne's rules from 2035 on):
            // the full-fidelity trailer after '!' carries rules with UTC transition dates and no daylight transitions.
            private const string Southern = "Custom/South;600;(UTC+10:00) South;AEST;AEDT;[01:01:2035;04:01:2035;60;[1;00:00:00;1;1;];[1;02:59:59.999;4;1;];][10:07:2035;12:31:2035;60;[1;02:00:00;10;7;];[1;23:59:59.999;12;31;];][01:01:2036;04:06:2036;60;[1;00:00:00;1;1;];[1;02:59:59.999;4;6;];][10:05:2036;12:31:2036;60;[1;02:00:00;10;5;];[1;23:59:59.999;12;31;];][01:01:2037;04:05:2037;60;[1;00:00:00;1;1;];[1;02:59:59.999;4;5;];][10:04:2037;12:31:9999;60;[0;02:00:00;10;1;0;];[0;03:00:00;4;1;0;];];!1;6;641945664000000000;1;642108959999999999;1;0;0;1;D;D;642108960000000000;1;642266207999999999;1;36000000000;0;1;F;20000;1;1;D;642266208000000000;1;642423455999999999;1;0;0;1;D;D;642423456000000000;1;642580703999999999;1;36000000000;0;1;F;20000;1;1;D;642580704000000000;1;642737951999999999;1;0;0;1;D;D;642737952000000000;1;3155378975999999999;0;36000000000;0;0;W;72000000000;10;1;0;W;108000000000;4;1;0;";

            // Custom zones work out their offsets year by year from their rules: one made from rules (its base offset
            // moves in 2035), its serialized copy, and the southern zone above, across 2034 to 2036 and at the ends of
            // DateTime's range, with their serialized strings and the serializer's errors.
            private static int CustomZones(int input)
            {
                var hash = 31;
                var start = TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1, 1, 1, 2, 0, 0), 3, 2, DayOfWeek.Sunday);
                var end = TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1, 1, 1, 2, 0, 0), 11, 1, DayOfWeek.Sunday);
                var zone = TimeZoneInfo.CreateCustomTimeZone("Custom/North", TimeSpan.FromHours(-5), "North", "North standard", "North daylight",
                [
                    TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(new DateTime(2000, 1, 1), new DateTime(2034, 12, 31), TimeSpan.FromHours(1), start, end),
                    TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(new DateTime(2035, 1, 1), DateTime.MaxValue.Date, TimeSpan.FromHours(1), start, end, TimeSpan.FromMinutes(30)),
                ]);
                var serialized = zone.ToSerializedString();
                foreach (var character in serialized) hash = Mix(hash, character);
                var copy = TimeZoneInfo.FromSerializedString(serialized);
                var southern = TimeZoneInfo.FromSerializedString(Southern);
                foreach (var character in southern.ToSerializedString()) hash = Mix(hash, character);
                hash = Mix(hash, (copy.HasSameRules(zone) ? 1 : 0) + (copy.Equals(zone) ? 2 : 0) + (southern.HasSameRules(zone) ? 4 : 0) + southern.GetAdjustmentRules().Length * 8);
                var first = new DateTime(2034, 6, 1, 0, 0, 0, DateTimeKind.Utc).AddHours(input * 53 % 8784);
                for (var step = 0; step < 120; step++)
                {
                    var utc = first.AddHours(step * 149);
                    var local = DateTime.SpecifyKind(utc, DateTimeKind.Unspecified);
                    foreach (var custom in new[] { zone, copy, southern })
                    {
                        hash = Mix(hash, (int)custom.GetUtcOffset(utc).TotalMinutes * 7 + (int)custom.GetUtcOffset(local).TotalMinutes);
                        hash = Mix(hash, (custom.IsDaylightSavingTime(utc) ? 1 : 0) + (custom.IsDaylightSavingTime(local) ? 2 : 0) + (custom.IsAmbiguousTime(local) ? 4 : 0) + (custom.IsInvalidTime(local) ? 8 : 0));
                        hash = Mix(hash, (int)(TimeZoneInfo.ConvertTimeFromUtc(utc, custom).Ticks / TimeSpan.TicksPerMinute % 1000003));
                        hash = Mix(hash, Thrown(() => TimeZoneInfo.ConvertTimeToUtc(local, custom)));
                    }
                }
                foreach (var custom in new[] { zone, southern })
                {
                    hash = Mix(hash, Thrown(() => TimeZoneInfo.ConvertTimeFromUtc(new DateTime(9999, 12, 31, 20, 0, 0, DateTimeKind.Utc), custom)));
                    hash = Mix(hash, Thrown(() => TimeZoneInfo.ConvertTimeToUtc(new DateTime(1, 1, 1, 1, 0, 0), custom)));
                    hash = Mix(hash, Thrown(() => TimeZoneInfo.ConvertTimeToUtc(new DateTime(9999, 12, 31, 23, 0, 0), custom)));
                }
                hash = Mix(hash, Thrown(() => TimeZoneInfo.FromSerializedString("")));
                hash = Mix(hash, Thrown(() => TimeZoneInfo.FromSerializedString("Custom/Bad;60")));
                hash = Mix(hash, Thrown(() => TimeZoneInfo.FromSerializedString(Southern.Replace(";!1;6;", ";!1;9999;"))));
                return hash;
            }

            public static int Run(int input)
            {
                var hash = 23;
                var northern = new DaylightTime(new DateTime(2024, 3, 10, 2, 0, 0), new DateTime(2024, 11, 3, 2, 0, 0), TimeSpan.FromHours(1));
                var southern = new DaylightTime(new DateTime(2024, 10, 6, 2, 0, 0), new DateTime(2024, 4, 7, 3, 0, 0), TimeSpan.FromHours(1));
                var negative = new DaylightTime(new DateTime(2024, 3, 10, 2, 0, 0), new DateTime(2024, 11, 3, 2, 0, 0), TimeSpan.FromHours(-1));
                var empty = new DaylightTime(new DateTime(2024, 3, 10), new DateTime(2024, 3, 10), TimeSpan.Zero);
                var start = new DateTime(2024, 1, 1).AddHours(input * 37 % 8784);
                for (var step = 0; step < 40; step++)
                {
                    var time = start.AddHours(step * 211);
                    var bits = (TimeZone.IsDaylightSavingTime(time, northern) ? 1 : 0)
                        + (TimeZone.IsDaylightSavingTime(time, southern) ? 2 : 0)
                        + (TimeZone.IsDaylightSavingTime(time, negative) ? 4 : 0)
                        + (TimeZone.IsDaylightSavingTime(time, empty) ? 8 : 0);
                    hash = Mix(hash, bits);
                }
                foreach (var edge in new[] { northern.Start, northern.Start.AddTicks(-1), northern.End, northern.End.AddHours(-1), northern.End.AddTicks(-1) })
                {
                    hash = Mix(hash, TimeZone.IsDaylightSavingTime(edge, northern) ? 1 : 0);
                }
                try
                {
                    TimeZone.IsDaylightSavingTime(start, null!);
                    hash = Mix(hash, 1);
                }
                catch (ArgumentNullException exception)
                {
                    hash = Mix(hash, exception.ParamName == "daylightTimes" ? 2 : 3);
                }
                return Mix(Mix(hash, Rules(input)), CustomZones(input));
            }
        }
        """;
}
