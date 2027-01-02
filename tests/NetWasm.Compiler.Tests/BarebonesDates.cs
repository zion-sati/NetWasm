// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Globalization;
using System.Text.Unicode;

namespace NetWasm.Compiler.Tests.BarebonesPrograms;

// Compiled into the tests, and as a barebones program: both return the same. The low four bits of the input choose what runs, and the
// others its values. Nothing here asks for the local time zone. Where there are cultures, the
// provider and the current culture are the invariant one.
internal static partial class BarebonesDates
{
    public const int Count = 16;
    private const int ValuesPerInput = 8;

    public static int Run(int input, IFormatProvider? provider)
    {
        var values = new Values((ulong)input * 0x9E3779B97F4A7C15);
        var result = new Mixer();
        for (int i = 0; i < ValuesPerInput; i++)
        {
            switch (input & 15)
            {
                case 0: Parts(values.Duration(), ref result); break;
                case 1: Scaled(ref values, ref result); break;
                case 2: Sums(values.Duration(), values.Duration(), ref result); break;
                case 3: Constant(ref values, provider, ref result); break;
                case 4: Parts(values.Moment(), ref result); break;
                case 5: Moved(ref values, ref result); break;
                case 6: Differences(values.Moment(), values.Moment(), ref result); break;
                case 7: Written(values.Moment(), provider, ref result); break;
                case 8: Read(ref values, provider, ref result); break;
                case 9: Parts(values.MomentWithOffset(), values.MomentWithOffset(), ref result); break;
                case 10: Written(values.MomentWithOffset(), provider, ref result); break;
                case 11: Dates(ref values, provider, ref result); break;
                case 12: Times(ref values, provider, ref result); break;
                case 13: UnixTimes(ref values, ref result); break;
                case 14: ReadOffset(ref values, provider, ref result); break;
                default: Counts(ref values, ref result); break;
            }
        }
        return result.Value;
    }

    private static void Parts(TimeSpan value, ref Mixer result)
    {
        result.Add(value.Days * 31 + value.Hours);
        result.Add(value.Minutes * 31 + value.Seconds);
        result.Add(value.Milliseconds * 31 + value.Microseconds * 7 + value.Nanoseconds);
        result.Add(value.TotalDays);
        result.Add(value.TotalHours);
        result.Add(value.TotalMinutes);
        result.Add(value.TotalSeconds);
        result.Add(value.TotalMilliseconds);
        result.Add(value.TotalMicroseconds);
        result.Add(value.TotalNanoseconds);
        result.Add(value.GetHashCode());
        result.Add(new TimeSpan(value.Days, value.Hours, value.Minutes, value.Seconds, value.Milliseconds, value.Microseconds).Ticks);
        result.Add(new TimeSpan(value.Hours, value.Minutes, value.Seconds).Ticks + new TimeSpan(value.Days, value.Hours, value.Minutes, value.Seconds).Ticks);
        result.Add(value.Ticks == long.MinValue ? 0 : value.Duration().Ticks * 3 + value.Negate().Ticks);
    }

    private static void Scaled(ref Values values, ref Mixer result)
    {
        double amount = values.Fraction() * 20_000 - 10_000;
        result.Add(TimeSpan.FromDays(amount).Ticks);
        result.Add(TimeSpan.FromHours(amount).Ticks);
        result.Add(TimeSpan.FromMinutes(amount).Ticks);
        result.Add(TimeSpan.FromSeconds(amount).Ticks);
        result.Add(TimeSpan.FromMilliseconds(amount).Ticks);
        result.Add(TimeSpan.FromMicroseconds(amount).Ticks);
        int whole = (int)amount;
        result.Add((TimeSpan.FromDays(whole) + TimeSpan.FromHours(whole) + TimeSpan.FromTicks(whole)).Ticks);
        result.Add((TimeSpan.FromMinutes((long)whole) + TimeSpan.FromSeconds((long)whole) + TimeSpan.FromMilliseconds((long)whole)).Ticks);
        TimeSpan value = TimeSpan.FromHours(amount);
        result.Add((value * 1.37).Ticks + (0.25 * value).Ticks * 3);
        result.Add((value / 7.3).Ticks);
        result.Add(value / TimeSpan.FromSeconds(amount + 20_000));
    }

    private static void Sums(TimeSpan first, TimeSpan second, ref Mixer result)
    {
        first = new TimeSpan(first.Ticks / 2);
        second = new TimeSpan(second.Ticks / 2);
        result.Add((first + second).Ticks);
        result.Add((first - second).Ticks);
        result.Add((-first).Ticks + (+second).Ticks);
        result.Add(first.CompareTo(second) + (first < second ? 2 : 0) + (first >= second ? 4 : 0) + (first == second ? 8 : 0) + (first.Equals(second) ? 16 : 0));
        result.Add(first > TimeSpan.Zero && first <= TimeSpan.MaxValue && first != TimeSpan.MinValue ? 1 : 0);
    }

    private static void Constant(ref Values values, IFormatProvider? provider, ref Mixer result)
    {
        Span<char> text = stackalloc char[80];
        Span<byte> utf8 = stackalloc byte[80];
        TimeSpan value = values.Duration();
        ReadOnlySpan<char> formats = "ctTgG";
        for (int i = 0; i < formats.Length; i++)
        {
            result.Add(value.TryFormat(text, out int length, formats.Slice(i, 1), provider) ? length : -1);
            result.Add(text[..length]);
            result.Add(value.TryFormat(utf8, out length, formats.Slice(i, 1), provider) ? length : -1);
            result.Add(utf8[..length]);
            result.Add(value.TryFormat(text[..(length - 1)], out _, formats.Slice(i, 1), provider) ? 1 : 0);
        }
        result.Add(text.TryWrite($"[{value}|{value:g}]", out int written) ? written : -1);
        result.Add(text[..written]);
        result.Add(Utf8.TryWrite(utf8, $"{value:G}/{value}", out written) ? written : -1);
        result.Add(utf8[..written]);
        result.Add(value.TryFormat(text, out written, default, provider) ? written : -1);
        result.Add(ParseConstant(text[..written], out TimeSpan parsed) ? parsed.Ticks : -1);

        int start = values.Next(3) == 0 ? 1 : 0;
        text[0] = '-';
        int end = Values.Write(text, start, values.Next(12_000_000), 1 + values.Next(8));
        text[end++] = '.';
        end = Values.Write(text, end, values.Next(26), 2);
        text[end++] = ':';
        end = Values.Write(text, end, values.Next(62), 2);
        if (values.Next(4) != 0)
        {
            text[end++] = ':';
            end = Values.Write(text, end, values.Next(62), 1 + values.Next(2));
            if (values.Next(3) != 0) end = values.WriteFraction(text, end, 9);
        }
        result.Add(ParseConstant(text[(start ^ values.Next(2))..end], out parsed) ? parsed.Ticks : -1);
    }

    private static void Parts(DateTime value, ref Mixer result)
    {
        result.Add(value.Year * 400 + value.Month * 31 + value.Day);
        result.Add(value.Hour * 3600 + value.Minute * 60 + value.Second);
        result.Add(value.Millisecond * 1000 + value.Microsecond + value.Nanosecond * 7);
        result.Add((int)value.DayOfWeek * 1000 + value.DayOfYear);
        result.Add(value.Date.Ticks + value.TimeOfDay.Ticks * 3 + (int)value.Kind);
        result.Add(DateTime.DaysInMonth(value.Year, value.Month) + (DateTime.IsLeapYear(value.Year) ? 100 : 0));
        result.Add(new DateTime(value.Year, value.Month, value.Day).Ticks);
        result.Add(new DateTime(value.Year, value.Month, value.Day, value.Hour, value.Minute, value.Second, value.Millisecond, value.Microsecond, value.Kind).Ticks);
        result.Add(new DateTime(value.Year, value.Month, value.Day, value.Hour, value.Minute, value.Second, DateTimeKind.Utc).Ticks);
        result.Add(new DateTime(DateOnly.FromDateTime(value), TimeOnly.FromDateTime(value), value.Kind) == value ? 1 : 0);
        result.Add(value.GetHashCode());
        result.Add(value.Year > 1601 ? DateTime.SpecifyKind(value, DateTimeKind.Utc).ToFileTimeUtc() : 0);
        result.Add(value.Year > 1601 ? DateTime.FromFileTimeUtc(value.Ticks / 16).Ticks : 0);
        result.Add(value.Year >= 100 ? DateTime.FromOADate(value.ToOADate()).Ticks : 0);
    }

    private static void Moved(ref Values values, ref Mixer result)
    {
        DateTime value = new DateTime(1000 + values.Next(8000), 1 + values.Next(12), 1 + values.Next(28)).AddTicks(values.Next(int.MaxValue));
        double amount = values.Fraction() * 20_000 - 10_000;
        int whole = (int)amount;
        result.Add(value.AddDays(amount).Ticks);
        result.Add(value.AddHours(amount).Ticks);
        result.Add(value.AddMinutes(amount).Ticks);
        result.Add(value.AddSeconds(amount).Ticks);
        result.Add(value.AddMilliseconds(amount).Ticks);
        result.Add(value.AddMicroseconds(amount).Ticks);
        result.Add(value.AddMonths(whole).Ticks);
        result.Add(value.AddYears(whole / 11).Ticks);
        result.Add(value.AddTicks(whole).Ticks);
        result.Add(value.Add(TimeSpan.FromMinutes((long)whole)).Ticks);
        var offset = new DateTimeOffset(value, TimeSpan.FromMinutes((long)(whole % 840)));
        result.Add(offset.AddDays(amount).UtcTicks);
        result.Add(offset.AddMonths(whole).Ticks + offset.AddYears(whole / 11).Ticks);
        result.Add(offset.AddHours(amount).Ticks + offset.AddMinutes(amount).Ticks + offset.AddSeconds(amount).Ticks);
        result.Add(offset.AddMilliseconds(amount).Ticks + offset.AddMicroseconds(amount).Ticks + offset.AddTicks(whole).Ticks);
    }

    private static void Differences(DateTime first, DateTime second, ref Mixer result)
    {
        result.Add((first - second).Ticks + first.Subtract(second).Ticks * 3);
        result.Add(first.CompareTo(second) + DateTime.Compare(second, first) * 3);
        result.Add((first < second ? 1 : 0) + (first <= second ? 2 : 0) + (first == second ? 4 : 0) + (first.Equals(second) ? 8 : 0));
        result.Add(first >= DateTime.MinValue && first <= DateTime.MaxValue && second != DateTime.UnixEpoch ? 1 : 0);
        TimeSpan half = new TimeSpan((first - second).Ticks / 2);
        result.Add((first - half).Ticks + (second + half).Ticks * 3);
        var (date, time) = first;
        result.Add(date.DayNumber + time.Ticks);
        result.Add((int)DateTime.SpecifyKind(first, DateTimeKind.Utc).Kind);
    }

    private static void Written(DateTime value, IFormatProvider? provider, ref Mixer result)
    {
        if (value.Kind == DateTimeKind.Local) value = DateTime.SpecifyKind(value, DateTimeKind.Utc);
        Span<char> text = stackalloc char[40];
        Span<byte> utf8 = stackalloc byte[40];
        ReadOnlySpan<char> formats = "sGuRroO";
        int length = 0;
        for (int i = 0; i < formats.Length; i++)
        {
            result.Add(value.TryFormat(text, out length, formats.Slice(i, 1), provider) ? length : -1);
            result.Add(text[..length]);
            result.Add(value.TryFormat(utf8, out length, formats.Slice(i, 1), provider) ? length : -1);
            result.Add(utf8[..length]);
            result.Add(value.TryFormat(utf8[..(length - 1)], out _, formats.Slice(i, 1), provider) ? 1 : 0);
        }
        Interpolated(value, ref result);
        result.Add(DateTime.Parse(text[..length], provider, DateTimeStyles.RoundtripKind) == value ? 1 : 0);
        result.Add(value.TryFormat(text, out length, default, provider) ? length : -1);
        result.Add(text[..length]);
    }

    private static void Interpolated<T>(T value, ref Mixer result)
    {
        Span<char> text = stackalloc char[100];
        Span<byte> utf8 = stackalloc byte[100];
        result.Add(text.TryWrite($"[{value}|{value:O}]", out int length) ? length : -1);
        result.Add(text[..length]);
        result.Add(Utf8.TryWrite(utf8, $"[{value}|{value:O}]", out length) ? length : -1);
        result.Add(utf8[..length]);
    }

    private static void Read(ref Values values, IFormatProvider? provider, ref Mixer result)
    {
        Span<char> text = stackalloc char[64];
        int length = values.WriteDateTime(text, out bool hasOffset);
        DateTimeStyles styles = hasOffset ? DateTimeStyles.AdjustToUniversal
            : values.Next(3) switch { 0 => DateTimeStyles.RoundtripKind, 1 => DateTimeStyles.AdjustToUniversal, _ => DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal };
        bool valid = DateTime.TryParse(text[..length], provider, styles, out DateTime value);
        result.Add(valid ? value.Ticks * 4 + (int)value.Kind : -1);
    }

    private static void Parts(DateTimeOffset first, DateTimeOffset second, ref Mixer result)
    {
        result.Add(first.Year * 400 + first.Month * 31 + first.Day);
        result.Add(first.Hour * 3600 + first.Minute * 60 + first.Second);
        result.Add(first.Millisecond * 1000 + first.Microsecond + first.Nanosecond * 7);
        result.Add((int)first.DayOfWeek * 1000 + first.DayOfYear + first.TotalOffsetMinutes * 7);
        result.Add(first.DateTime.Ticks + first.UtcDateTime.Ticks * 3 + first.Offset.Ticks + first.Date.Ticks + first.TimeOfDay.Ticks);
        result.Add(first.GetHashCode());
        result.Add((first - second).Ticks);
        result.Add(first.CompareTo(second) + (first < second ? 2 : 0) + (first == second ? 4 : 0) + (first.EqualsExact(second) ? 8 : 0) + (first.Equals(second) ? 16 : 0));
        result.Add(first.ToOffset(TimeSpan.Zero).EqualsExact(first.ToUniversalTime()) ? 1 : 0);
        result.Add(first.ToUnixTimeMilliseconds() + first.ToUnixTimeSeconds() * 3);
        result.Add((first + TimeSpan.FromHours(1) - second.TimeOfDay).Ticks);
        result.Add(new DateTimeOffset(first.Year, first.Month, first.Day, first.Hour, first.Minute, first.Second, first.Millisecond, first.Offset).UtcTicks);
    }

    private static void Written(DateTimeOffset value, IFormatProvider? provider, ref Mixer result)
    {
        Span<char> text = stackalloc char[40];
        Span<byte> utf8 = stackalloc byte[40];
        ReadOnlySpan<char> formats = "sGuRroO";
        int length = 0;
        for (int i = 0; i < formats.Length; i++)
        {
            result.Add(value.TryFormat(text, out length, formats.Slice(i, 1), provider) ? length : -1);
            result.Add(text[..length]);
            result.Add(value.TryFormat(utf8, out length, formats.Slice(i, 1), provider) ? length : -1);
            result.Add(utf8[..length]);
            result.Add(value.TryFormat(utf8[..(length - 1)], out _, formats.Slice(i, 1), provider) ? 1 : 0);
        }
        Interpolated(value, ref result);
        result.Add(DateTimeOffset.Parse(text[..length], provider).EqualsExact(value) ? 1 : 0);
        result.Add(value.TryFormat(text, out length, default, provider) ? length : -1);
        result.Add(text[..length]);
    }

    private static void ReadOffset(ref Values values, IFormatProvider? provider, ref Mixer result)
    {
        Span<char> text = stackalloc char[64];
        int length = values.WriteDateTime(text, out bool hasOffset);
        DateTimeStyles styles = values.Next(2) == 0 || !hasOffset ? DateTimeStyles.AssumeUniversal : DateTimeStyles.AdjustToUniversal;
        bool valid = DateTimeOffset.TryParse(text[..length], provider, styles, out DateTimeOffset value);
        result.Add(valid ? value.Ticks * 7 + value.TotalOffsetMinutes : -1);
    }

    private static void Dates(ref Values values, IFormatProvider? provider, ref Mixer result)
    {
        DateOnly value = DateOnly.FromDateTime(values.Moment()), other = DateOnly.FromDateTime(values.Moment());
        result.Add(value.DayNumber + value.DayOfYear * 7 + (int)value.DayOfWeek);
        result.Add(value.Year * 400 + value.Month * 31 + value.Day);
        result.Add(value.CompareTo(other) + (value < other ? 2 : 0) + (value == other ? 4 : 0) + (value >= other ? 8 : 0) + value.GetHashCode());
        result.Add(new DateOnly(value.Year, value.Month, value.Day) == DateOnly.FromDayNumber(value.DayNumber) ? 1 : 0);
        result.Add(new DateOnly(2000, 1, 31).AddMonths(values.Next(2000) - 1000).DayNumber + new DateOnly(2000, 2, 29).AddYears(values.Next(200) - 100).AddDays(values.Next(900)).DayNumber);
        result.Add(value.ToDateTime(new TimeOnly(3, 4, 5), DateTimeKind.Utc).Ticks);
        Span<char> text = stackalloc char[40];
        Span<byte> utf8 = stackalloc byte[40];
        ReadOnlySpan<char> formats = "dRrOo";
        int length = 0;
        for (int i = 0; i < formats.Length; i++)
        {
            result.Add(value.TryFormat(text, out length, formats.Slice(i, 1), provider) ? length : -1);
            result.Add(text[..length]);
            result.Add(value.TryFormat(utf8, out length, formats.Slice(i, 1), provider) ? length : -1);
            result.Add(utf8[..length]);
            result.Add(value.TryFormat(utf8[..(length - 1)], out _, formats.Slice(i, 1), provider) ? 1 : 0);
        }
        Interpolated(value, ref result);
        result.Add(DateOnly.Parse(text[..length], provider) == value ? 1 : 0);
        length = values.WriteDate(text);
        result.Add(DateOnly.TryParse(text[..length], provider, DateTimeStyles.None, out value) ? value.DayNumber : -1);
    }

    private static void Times(ref Values values, IFormatProvider? provider, ref Mixer result)
    {
        TimeOnly value = TimeOnly.FromDateTime(values.Moment()), other = TimeOnly.FromDateTime(values.Moment());
        result.Add(value.Hour * 3600 + value.Minute * 60 + value.Second);
        result.Add(value.Millisecond * 1000 + value.Microsecond + value.Nanosecond * 7);
        result.Add(value.CompareTo(other) + (value < other ? 2 : 0) + (value == other ? 4 : 0) + (value >= other ? 8 : 0) + value.GetHashCode());
        result.Add((value - other).Ticks + value.ToTimeSpan().Ticks + (value.IsBetween(other, new TimeOnly(12, 0)) ? 1 : 0));
        double amount = values.Fraction() * 200 - 100;
        result.Add(value.AddHours(amount, out int days).Ticks + days);
        result.Add(value.AddMinutes(amount).Ticks + value.Add(TimeSpan.FromHours(amount)).Ticks * 3);
        result.Add(new TimeOnly(value.Hour, value.Minute, value.Second, value.Millisecond, value.Microsecond).Ticks);
        Span<char> text = stackalloc char[40];
        Span<byte> utf8 = stackalloc byte[40];
        ReadOnlySpan<char> formats = "tRrOo";
        int length = 0;
        for (int i = 0; i < formats.Length; i++)
        {
            result.Add(value.TryFormat(text, out length, formats.Slice(i, 1), provider) ? length : -1);
            result.Add(text[..length]);
            result.Add(value.TryFormat(utf8, out length, formats.Slice(i, 1), provider) ? length : -1);
            result.Add(utf8[..length]);
            result.Add(value.TryFormat(utf8[..(length - 1)], out _, formats.Slice(i, 1), provider) ? 1 : 0);
        }
        Interpolated(value, ref result);
        result.Add(TimeOnly.Parse(text[..length], provider) == value ? 1 : 0);
        length = values.WriteTime(text, 0);
        result.Add(TimeOnly.TryParse(text[..length], provider, DateTimeStyles.None, out value) ? value.Ticks : -1);
    }

    private static void UnixTimes(ref Values values, ref Mixer result)
    {
        long seconds = values.Moment().Ticks / TimeSpan.TicksPerSecond - DateTime.UnixEpoch.Ticks / TimeSpan.TicksPerSecond;
        result.Add(DateTimeOffset.FromUnixTimeSeconds(seconds).Ticks);
        result.Add(DateTimeOffset.FromUnixTimeMilliseconds(seconds * 1000 + values.Next(1000)).Ticks);
        result.Add(DateTimeOffset.FromUnixTimeSeconds(seconds).ToUnixTimeSeconds());
        result.Add(DateTimeOffset.UnixEpoch.CompareTo(DateTimeOffset.FromUnixTimeSeconds(seconds)));
    }

    private static void Counts(ref Values values, ref Mixer result)
    {
        int year = 1 + values.Next(9999);
        int total = 0;
        for (int month = 1; month <= 12; month++) total = total * 3 + DateTime.DaysInMonth(year, month);
        result.Add(total + (int)new DateOnly(year, 1, 1).DayOfWeek);
        DateTime? some = values.Next(2) == 0 ? null : values.Moment();
        result.Add(some?.Ticks ?? 5);
    }

    // xorshift64*.
    private struct Values(ulong seed)
    {
        private ulong _state = seed | 1;

        private ulong Next()
        {
            _state ^= _state >> 12;
            _state ^= _state << 25;
            _state ^= _state >> 27;
            return _state * 0x2545F4914F6CDD1D;
        }

        public int Next(int exclusive) => (int)((Next() >> 32) * (ulong)exclusive >> 32);

        public double Fraction() => (Next() >> 11) * (1.0 / (1UL << 53));

        public TimeSpan Duration() => new TimeSpan(Next(16) switch
        {
            0 => long.MinValue,
            1 => long.MaxValue,
            2 => 0,
            3 => Next(3) - 1,
            _ => (long)Next() >> Next(64),
        });

        public DateTime Moment()
        {
            long most = DateTime.MaxValue.Ticks;
            long ticks = Next(16) switch
            {
                0 => 0,
                1 => most,
                2 => Next(int.MaxValue),
                3 => new DateTime(1 + Next(9999), 12, 31).Ticks + TimeSpan.TicksPerDay - 1,
                4 => new DateTime(1 + Next(9999), 3, 1).Ticks - Next(2),
                5 => new DateTime(1970 + Next(80), 1 + Next(12), 1 + Next(28)).Ticks,
                _ => (long)(Next() % (ulong)(most + 1)),
            };
            return new DateTime(ticks, (DateTimeKind)Next(3));
        }

        public DateTimeOffset MomentWithOffset()
        {
            long ticks = Math.Clamp(Moment().Ticks, TimeSpan.TicksPerDay * 2, DateTime.MaxValue.Ticks - TimeSpan.TicksPerDay * 2);
            return new DateTimeOffset(ticks, new TimeSpan((Next(1681) - 840) * TimeSpan.TicksPerMinute));
        }

        public static int Write(Span<char> text, int start, int value, int digits)
        {
            for (int index = start + digits - 1; index >= start; index--, value /= 10) text[index] = (char)('0' + value % 10);
            return start + digits;
        }

        public int WriteFraction(Span<char> text, int start, int most)
        {
            text[start++] = '.';
            for (int digits = 1 + Next(most); digits > 0; digits--) text[start++] = (char)('0' + Next(10));
            return start;
        }

        // A few of them are not in the calendar.
        public int WriteDate(Span<char> text)
        {
            int end = Write(text, 0, Next(8) == 0 ? Next(3) : 1 + Next(9999), 4);
            text[end] = '-';
            end = Write(text, end + 1, Next(20) == 0 ? Next(20) : 1 + Next(12), 2);
            text[end] = '-';
            return Write(text, end + 1, Next(8) == 0 ? 27 + Next(7) : 1 + Next(28), 2);
        }

        // 24:00 is left out, because .NET reads it only from version 11.
        public int WriteTime(Span<char> text, int start)
        {
            int end = Write(text, start, Next(20) == 0 ? 25 + Next(2) : Next(24), 2);
            text[end] = ':';
            bool whole = Next(10) == 0;
            end = Write(text, end + 1, whole ? 0 : Next(30) == 0 ? 60 : Next(60), 2);
            if (Next(4) == 0) return end;
            text[end] = ':';
            end = Write(text, end + 1, whole ? 0 : Next(30) == 0 ? 60 : Next(60), 2);
            return Next(3) == 0 ? end : WriteFraction(text, end, 12);
        }

        public int WriteDateTime(Span<char> text, out bool hasOffset)
        {
            hasOffset = false;
            int end = WriteDate(text);
            if (Next(8) == 0) return end;
            text[end] = Next(4) == 0 ? ' ' : 'T';
            end = WriteTime(text, end + 1);
            switch (Next(3))
            {
                case 0: return end;
                case 1:
                    text[end] = 'Z';
                    hasOffset = true;
                    return end + 1;
                default:
                    text[end] = Next(2) == 0 ? '+' : '-';
                    end = Write(text, end + 1, Next(16), 2);
                    text[end] = ':';
                    hasOffset = true;
                    return Write(text, end + 1, Next(61), 2);
            }
        }
    }

    private struct Mixer
    {
        private ulong _value;

        public readonly int Value => (int)(_value ^ _value >> 32);

        public void Add(long value) => _value = (_value ^ (ulong)value) * 0x100000001B3 + 0x9E3779B97F4A7C15;
        public void Add(double value) => Add(BitConverter.DoubleToInt64Bits(value));

        public void Add(ReadOnlySpan<char> text)
        {
            foreach (char value in text) Add((long)value);
        }

        public void Add(ReadOnlySpan<byte> text)
        {
            foreach (byte value in text) Add((long)value);
        }
    }
}
