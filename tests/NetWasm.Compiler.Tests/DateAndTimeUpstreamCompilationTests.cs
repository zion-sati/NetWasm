// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// DateTime, TimeSpan, DateTimeOffset, DateOnly and TimeOnly in UTC: calendar arithmetic, the binary, OLE Automation and
// file-time round trips, overflow and NaN, offset validation, and upstream's messages. Every expected value is what
// desktop .NET 11 returns for the same source (it returns 42 there).
public sealed class DateAndTimeUpstreamCompilationTests
{
    [Theory]
    [InlineData(false, WasmTarget.Wasm32)]
    [InlineData(true, WasmTarget.Wasm32)]
    [InlineData(false, WasmTarget.Wasm64)]
    [InlineData(true, WasmTarget.Wasm64)]
    public void BehavesAsDesktopDoes(bool optimize, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        ICompilationScenarioExecutor executor = new CompilationScenarioExecutor(assets);
        // The platform world, as an application has (so the fixture runs as an asynchronous Main, observed): below O2,
        // nothing proves these DateTimes are not local, so ToBinary and ToUniversalTime reach the local time zone (O2
        // and up fold the calls away).
        var result = executor.Execute(new CompilationScenario(
            "DateTimeUpstream", Source, "DateTimeUpstream.EntryPoint", optimize, target, 41, [])
        {
            WitPath = Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0"),
            WitWorld = "netwasm:platform/platform@1.0.0",
            ObserveMethodName = "Observe",
        });

        Assert.Equal(42, result);
    }

    private const string Source = """
        using System;
        using System.Globalization;
        namespace DateTimeUpstream;
        public static class EntryPoint
        {
            private static bool Throws<T>(Action action, string? messageStart = null) where T : Exception
            {
                try { action(); return false; }
                catch (T e) { return messageStart is null || e.Message.StartsWith(messageStart, StringComparison.Ordinal); }
            }

            public static int Observe(int input) => Run(input);

            public static int Run(int input)
            {
                var utc = new DateTime(2024, 2, 29, 13, 45, 30, 123, DateTimeKind.Utc).AddTicks(4567);
                if (utc.Ticks != 638448111301234567 || utc.DayOfWeek != DayOfWeek.Thursday || utc.DayOfYear != 60) return 1;
                if (utc.AddYears(1) != new DateTime(2025, 2, 28, 13, 45, 30, 123, DateTimeKind.Utc).AddTicks(4567)) return 2;
                if (utc.AddMonths(-12).Day != 28 || new DateTime(2024, 1, 31).AddMonths(1).Day != 29) return 3;
                if (DateTime.FromBinary(utc.ToBinary()) != utc || DateTime.FromBinary(utc.ToBinary()).Kind != DateTimeKind.Utc) return 4;
                if (DateTime.FromFileTimeUtc(utc.ToFileTimeUtc()) != utc || utc.ToFileTimeUtc() != 133536879301234567) return 5;
                if (new DateTime(1899, 12, 30).ToOADate() != 0 || DateTime.FromOADate(45351.5) != new DateTime(2024, 2, 29, 12, 0, 0)) return 6;
                if (DateTime.FromOADate(-1.25) != new DateTime(1899, 12, 29, 6, 0, 0)) return 7;
                if (!Throws<ArgumentOutOfRangeException>(() => DateTime.MaxValue.AddDays(1), "The added or subtracted value results in an un-representable DateTime.")) return 8;
                if (!Throws<ArgumentException>(() => DateTime.FromOADate(3e6), "Not a legal OleAut date.")) return 9;
                if (!Throws<ArgumentOutOfRangeException>(() => new DateTime(-1L), "Ticks must be between DateTime.MinValue.Ticks and DateTime.MaxValue.Ticks.")) return 10;
                if (!Throws<ArgumentException>(() => new DateTime(0, (DateTimeKind)7), "Invalid DateTimeKind value.")) return 11;
                if (!Throws<ArgumentException>(() => utc.CompareTo("x"), "Object must be of type DateTime.")) return 12;
                if (!Throws<ArgumentOutOfRangeException>(() => DateTime.FromFileTimeUtc(-1), "Not a valid Win32 FileTime.")) return 13;
                if (DateTime.DaysInMonth(2100, 2) != 28 || !DateTime.IsLeapYear(2000) || DateTime.IsLeapYear(1900)) return 14;
                if (DateTime.SpecifyKind(utc, DateTimeKind.Unspecified).Kind != DateTimeKind.Unspecified || utc.ToUniversalTime() != utc) return 15;
                if (DateTime.UnixEpoch != new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc) || utc.Microsecond != 456 || utc.Nanosecond != 700) return 16;
                if ((utc - DateTime.UnixEpoch).TotalSeconds != 1709214330.1234567) return 17;
                utc.Deconstruct(out DateOnly dateOnly, out TimeOnly timeOnly);
                if (dateOnly != new DateOnly(2024, 2, 29) || timeOnly.Ticks != utc.TimeOfDay.Ticks) return 18;

                var span = TimeSpan.FromHours(25.5);
                if (span.Days != 1 || span.Hours != 1 || span.Minutes != 30 || span.TotalMinutes != 1530) return 20;
                if (TimeSpan.FromDays(1, 2, 3, 4, 5, 6) != new TimeSpan(1, 2, 3, 4, 5) + TimeSpan.FromMicroseconds(6)) return 21;
                if (!Throws<OverflowException>(() => TimeSpan.FromDays(1e300), "TimeSpan overflowed because the duration is too long.")) return 22;
                if (!Throws<ArgumentException>(() => TimeSpan.FromHours(double.NaN), "TimeSpan does not accept floating point Not-a-Number values.")) return 23;
                if (!Throws<ArgumentException>(() => _ = span * double.NaN, "TimeSpan does not accept floating point Not-a-Number values.")) return 24;
                if (!Throws<OverflowException>(() => _ = TimeSpan.MinValue.Duration(), "The duration cannot be returned for TimeSpan.MinValue because the absolute value of TimeSpan.MinValue exceeds the value of TimeSpan.MaxValue.")) return 25;
                if (!Throws<OverflowException>(() => _ = -TimeSpan.MinValue, "Negating the minimum value of a twos complement number is invalid.")) return 26;
                if (!Throws<ArgumentException>(() => span.CompareTo("x"), "Object must be of type TimeSpan.")) return 27;
                if (span / TimeSpan.FromMinutes(30) != 51 || (span / 2).TotalMinutes != 765 || span.ToString() != "1.01:30:00" || span.ToString("c") != "1.01:30:00") return 28;
                if (TimeSpan.Parse("-1.02:03:04.5", CultureInfo.InvariantCulture) != -new TimeSpan(1, 2, 3, 4, 500)) return 29;
                if (!Throws<ArgumentOutOfRangeException>(() => TimeSpan.FromSeconds(long.MaxValue), "TimeSpan overflowed because the duration is too long.")) return 30;

                var offset = new DateTimeOffset(2024, 2, 29, 13, 45, 30, TimeSpan.FromHours(5.5));
                if (offset.UtcDateTime != new DateTime(2024, 2, 29, 8, 15, 30, DateTimeKind.Utc) || offset.Offset.TotalMinutes != 330) return 40;
                if (offset.ToUnixTimeSeconds() != 1709194530 || DateTimeOffset.FromUnixTimeMilliseconds(1709194530123).Millisecond != 123) return 41;
                if (offset.ToOffset(TimeSpan.Zero) != offset || offset.ToOffset(TimeSpan.Zero).Hour != 8) return 42;
                if (!Throws<ArgumentException>(() => new DateTimeOffset(2024, 1, 1, 0, 0, 0, TimeSpan.FromSeconds(30)), "Offset must be specified in whole minutes.")) return 43;
                if (!Throws<ArgumentOutOfRangeException>(() => new DateTimeOffset(2024, 1, 1, 0, 0, 0, TimeSpan.FromHours(15)), "Offset must be within plus or minus 14 hours.")) return 44;
                if (!Throws<ArgumentException>(() => new DateTimeOffset(utc, TimeSpan.FromHours(1)), "The UTC Offset for Utc DateTime instances must be 0.")) return 45;
                if (!Throws<ArgumentOutOfRangeException>(() => new DateTimeOffset(DateTime.MinValue, TimeSpan.FromHours(1)), "The UTC time represented when the offset is applied must be between year 0 and 10,000.")) return 46;
                if (!Throws<ArgumentException>(() => ((IComparable)offset).CompareTo("x"), "Object must be of type DateTimeOffset.")) return 47;
                if (DateTimeOffset.Parse("2024-02-29T13:45:30+05:30", CultureInfo.InvariantCulture) != offset || offset.ToString("o", CultureInfo.InvariantCulture) != "2024-02-29T13:45:30.0000000+05:30") return 48;
                if (offset.EqualsExact(offset.ToOffset(TimeSpan.Zero)) || !offset.Equals(offset.ToOffset(TimeSpan.Zero))) return 49;

                var day = new DateOnly(2024, 2, 29);
                if (day.AddYears(1) != new DateOnly(2025, 2, 28) || day.DayNumber != 738944 || DateOnly.FromDayNumber(738944) != day) return 60;
                if (day.ToDateTime(new TimeOnly(1, 2)) != new DateTime(2024, 2, 29, 1, 2, 0) || day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) != "2024-02-29") return 61;
                if (!Throws<ArgumentOutOfRangeException>(() => DateOnly.MaxValue.AddDays(1), "Value to add was out of range.")) return 62;
                if (!Throws<ArgumentException>(() => day.CompareTo("x"), "Object must be of type DateOnly.")) return 63;
                var time = new TimeOnly(23, 30);
                if (time.Add(TimeSpan.FromHours(1), out var wrapped) != new TimeOnly(0, 30) || wrapped != 1 || time.AddHours(-24.5) != new TimeOnly(23, 0)) return 64;
                if (!time.IsBetween(new TimeOnly(22, 0), new TimeOnly(1, 0)) || time.IsBetween(new TimeOnly(1, 0), new TimeOnly(22, 0))) return 65;
                if ((new TimeOnly(1, 0) - time) != TimeSpan.FromMinutes(90) || TimeOnly.FromTimeSpan(TimeSpan.FromMinutes(90)) != new TimeOnly(1, 30)) return 66;
                if (!Throws<ArgumentOutOfRangeException>(() => new TimeOnly(TimeSpan.TicksPerDay), "Ticks must be between 0 and and TimeOnly.MaxValue.Ticks.")) return 67;
                if (!Throws<ArgumentException>(() => time.CompareTo("x"), "Object must be of type TimeOnly.")) return 68;
                if (time.ToString("HH:mm:ss", CultureInfo.InvariantCulture) != "23:30:00" || TimeOnly.Parse("07:05", CultureInfo.InvariantCulture) != new TimeOnly(7, 5)) return 69;
                return 42;
            }
        }
        """;
}
