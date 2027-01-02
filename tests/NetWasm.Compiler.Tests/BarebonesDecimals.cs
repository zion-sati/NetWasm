// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Globalization;
using System.Text.Unicode;

// A barebones program has no cultures, and the test sets the invariant one.
#pragma warning disable CA1305

namespace NetWasm.Compiler.Tests.BarebonesPrograms;

// Compiled into the tests, and as a barebones program: both return the same. The low three bits of the input choose what runs, and the
// others its values.
internal static class BarebonesDecimals
{
    // What .NET 10 converts less exactly than .NET 11.
    public const int FloatingKind = 7;

    private const int ValuesPerInput = 8;
    private const decimal Price = 1234.5600m;

    public static int Run(int input)
    {
        var values = new Values((ulong)input * 0x9E3779B97F4A7C15);
        var result = new Mixer();
        for (int i = 0; i < ValuesPerInput; i++)
        {
            switch (input & 7)
            {
                case 0: Calculated(values.Decimal(), values.Decimal(), ref result); break;
                case 1: Compared(ref values, ref result); break;
                case 2: Rounded(values.Decimal(), values.Next(29), ref result); break;
                case 3: Converted(values.Decimal(), ref values, ref result); break;
                case 4: Written(values.Decimal(), ref result); break;
                case 5: Read(ref values, ref result); break;
                case 6: Constants(ref values, ref result); break;
                default: Floating(ref values, ref result); break;
            }
        }
        return result.Value;
    }

    // Results that would be too large are left out, as they are errors.
    private static void Calculated(decimal first, decimal second, ref Mixer result)
    {
        const double most = 7.9e28;
        double x = (double)first, y = (double)second;
        if (Math.Abs(x + y) < most) result.Add(first + second);
        if (Math.Abs(x - y) < most) result.Add(first - second);
        if (Math.Abs(x * y) < most) result.Add(first * second);
        if (second != 0 && Math.Abs(x / y) < most) result.Add(first / second);
        if (second != 0 && Math.Abs(x / y) < most) result.Add(first % second);
        if (Math.Abs(x) < most)
        {
            decimal next = first;
            next++;
            result.Add(next);
            next = first;
            next--;
            result.Add(next);
            next += 0.5m;
            result.Add(next);
        }
        result.Add(-first);
        result.Add(+first);
        result.Add(decimal.Negate(second));
    }

    private static void Compared(ref Values values, ref Mixer result)
    {
        decimal first = values.Decimal();
        decimal second = values.Next(3) == 0 ? values.Decimal() : values.Near(first);
        result.Add(first.CompareTo(second));
        result.Add(decimal.Compare(second, first));
        result.Add((first < second ? 1 : 0) + (first <= second ? 2 : 0) + (first > second ? 4 : 0) + (first >= second ? 8 : 0));
        result.Add((first == second ? 1 : 0) + (first.Equals(second) ? 2 : 0) + (first != second ? 4 : 0));
        result.Add(first.GetHashCode());
        result.Add(second.GetHashCode());
        result.Add(Math.Max(first, second));
        result.Add(Math.Min(first, second));
        result.Add(Math.Abs(first));
        result.Add(Math.Sign(second));
        result.Add(first <= second ? Math.Clamp(1m, first, second) : decimal.Clamp(1m, second, first));
        result.Add((decimal.IsNegative(first) ? 1 : 0) + (first == decimal.Truncate(first) ? 2 : 0));
    }

    private static void Rounded(decimal value, int places, ref Mixer result)
    {
        for (int mode = 0; mode <= (int)MidpointRounding.ToPositiveInfinity; mode++)
        {
            result.Add(decimal.Round(value, places, (MidpointRounding)mode));
            result.Add(Math.Round(value, (MidpointRounding)mode));
        }
        result.Add(Math.Round(value));
        result.Add(Math.Round(value, places));
        result.Add(Math.Floor(value));
        result.Add(Math.Ceiling(value));
        result.Add(Math.Truncate(value));
        result.Add(decimal.Floor(value));
        result.Add(value.Scale);
    }

    private static void Converted(decimal value, ref Values values, ref Mixer result)
    {
        decimal whole = Math.Abs(decimal.Truncate(value));
        if (whole <= 127) result.Add((sbyte)value * 1000 + (byte)whole);
        if (whole <= 32767) result.Add((short)value * 100000L + (ushort)whole + (char)whole);
        if (whole <= int.MaxValue) result.Add((int)value ^ decimal.ToUInt32(whole));
        if (whole <= long.MaxValue) result.Add((long)value ^ (long)decimal.ToUInt64(whole));
        if (whole <= 922337203685477) result.Add(decimal.ToOACurrency(value));
        long bits = (long)values.Next() >> values.Next(64);
        result.Add(decimal.FromOACurrency(bits));
        result.Add((decimal)bits);
        result.Add((decimal)(ulong)bits);
        result.Add((decimal)(int)bits);
        result.Add((decimal)(uint)bits);
        result.Add((decimal)(sbyte)bits + (byte)bits + (short)bits + (ushort)bits + (char)bits);
        Span<int> parts = stackalloc int[4];
        result.Add(decimal.GetBits(value, parts));
        result.Add(new decimal(parts));
        result.Add(new decimal(parts[0], parts[1], parts[2], parts[3] < 0, (byte)(parts[3] >> 16)));
        result.Add(decimal.TryGetBits(value, parts[..3], out int length) ? length : -1);
    }

    private static void Written(decimal value, ref Mixer result)
    {
        Span<char> text = stackalloc char[120];
        Span<byte> utf8 = stackalloc byte[120];
        ReadOnlySpan<char> formats = "G F F0 F1 F4 F28 F33 E E0 e3 E28 E33 G0 G1 g5 G17 G28 G29 G35 ";
        while (!formats.IsEmpty)
        {
            int end = formats.IndexOf(' ');
            result.Add(value.TryFormat(text, out int length, formats[..end]) ? length : -1);
            result.Add(text[..length]);
            result.Add(value.TryFormat(utf8, out length, formats[..end]) ? length : -1);
            result.Add(utf8[..length]);
            result.Add(value.TryFormat(utf8[..(length - 1)], out _, formats[..end]) ? 1 : 0);
            formats = formats[(end + 1)..];
        }
        result.Add(value.TryFormat(text, out int written) ? written : -1);
        result.Add(text[..written]);
        result.Add(decimal.Parse(text[..written], NumberStyles.Number));
        result.Add(text.TryWrite($"[{value}|{value:F2}|{value,40}]", out written) ? written : -1);
        result.Add(text[..written]);
        result.Add(Utf8.TryWrite(utf8, $"{value:E4}/{value}", out written) ? written : -1);
        result.Add(utf8[..written]);
    }

    // A number of up to 40 digits, or the text of a decimal, with a change in most of them.
    private static void Read(ref Values values, ref Mixer result)
    {
        Span<char> text = stackalloc char[80];
        int length = 0;
        if (values.Next(3) == 0)
        {
            values.Decimal().TryFormat(text, out length, default);
        }
        else
        {
            if (values.Next(4) == 0) text[length++] = '-';
            int digits = values.Next(40) + 1;
            int point = values.Next(digits + 8);
            int tail = values.Next(digits + 1);
            for (int i = 0; i < digits; i++)
            {
                if (i == point) text[length++] = '.';
                text[length++] = i < tail ? (char)('0' + values.Next(10)) : i == tail ? '5' : '0';
            }
            if (values.Next(4) == 0) text[length - 1] = '1';
            if (values.Next(4) == 0)
            {
                text[length++] = values.Next(2) == 0 ? 'e' : 'E';
                if (values.Next(2) == 0) text[length++] = values.Next(2) == 0 ? '+' : '-';
                text[length++] = (char)('0' + values.Next(4));
                text[length++] = (char)('0' + values.Next(10));
            }
        }
        ReadOnlySpan<char> changes = " ,.-+eE059\0\tx";
        for (int count = values.Next(3); count > 0; count--)
        {
            int place = values.Next(4) == 0 ? length : values.Next(4) == 0 ? 0 : values.Next(length);
            for (int i = length; i > place; i--) text[i] = text[i - 1];
            text[place] = changes[values.Next(changes.Length)];
            length++;
        }

        Span<byte> utf8 = stackalloc byte[80];
        for (int i = 0; i < length; i++) utf8[i] = (byte)text[i];
        ReadOnlySpan<NumberStyles> styles = [NumberStyles.Number, NumberStyles.Float, NumberStyles.Number | NumberStyles.AllowExponent,
            NumberStyles.None, NumberStyles.AllowDecimalPoint | NumberStyles.AllowTrailingSign, NumberStyles.Integer];
        foreach (var style in styles)
        {
            result.Add(decimal.TryParse(text[..length], style, null, out decimal value) ? 1 : 0);
            result.Add(value);
            result.Add(decimal.TryParse(utf8[..length], style, null, out value) ? 1 : 0);
            result.Add(value);
        }
    }

    private static decimal Tax(decimal amount, decimal rate = 0.175m, decimal? least = null) => Math.Max(amount * rate, least ?? 0.01m);

    private static void Constants(ref Values values, ref Mixer result)
    {
        result.Add(Price);
        result.Add(Price * values.Next(1000) + 0.0000000000000000000000000001m);
        result.Add(79228162514264337593543950335m - values.Next(1000));
        result.Add(-79228162514264337593543950335m);
        result.Add(1e20m + 1.50m + -0.00m);
        result.Add(default(decimal));
        result.Add(new decimal());
        result.Add(decimal.MaxValue);
        result.Add(decimal.MinValue);
        result.Add(decimal.One + decimal.MinusOne + decimal.Zero);
        result.Add(Tax(values.Next(100000)));
        result.Add(Tax(values.Next(100), least: 3));
        result.Add((values.Next(5) * 0.25m) switch { 0m => 1, 0.25m => 2, 0.5m => 3, > 0.9m => 4, _ => 5 });
        Span<decimal> sorted = [3.5m, -1m, values.Next(7), 0.25m, 3.50m];
        sorted.Sort();
        foreach (decimal value in sorted) result.Add(value);
        result.Add(sorted.IndexOf(0.250m));
    }

    private static void Floating(ref Values values, ref Mixer result)
    {
        decimal value = values.Decimal();
        result.Add(BitConverter.DoubleToInt64Bits((double)value));
        result.Add(BitConverter.SingleToInt32Bits((float)value));
        result.Add(decimal.ToDouble(-value) < 0 ? 1 : 0);

        // Below the largest decimal, and down to what is too small for one.
        ulong bits = values.Next();
        double number = BitConverter.Int64BitsToDouble((long)(bits & 0x800FFFFFFFFFFFFF | (ulong)(1023 + 95 - values.Next(200)) << 52));
        result.Add((decimal)number);
        result.Add(new decimal((float)number));
        number = values.Next(100000) / 1000.0;
        result.Add((decimal)number);
        result.Add((decimal)(float)number);
    }

    private struct Values(ulong seed)
    {
        private ulong _state = seed | 1;

        public ulong Next()
        {
            _state ^= _state >> 12;
            _state ^= _state << 25;
            _state ^= _state >> 27;
            return _state * 0x2545F4914F6CDD1D;
        }

        public int Next(int exclusive) => (int)((Next() >> 32) * (ulong)exclusive >> 32);

        public decimal Decimal()
        {
            bool negative = Next(3) == 0;
            byte scale = (byte)Next(29);
            ulong low = Next();
            switch (Next(8))
            {
                case 0: return new decimal(0, 0, 0, negative, scale);
                case 1: return new decimal(-1, -1, -1, negative, scale);
                case 2: return new decimal(Next(1000), 0, 0, negative, (byte)Next(4));
                case 3: return new decimal(Next(100000) * 1000, 0, 0, negative, (byte)Next(7));
                case 4: return new decimal((int)low, 0, 0, negative, scale);
                case 5: return new decimal((int)low, (int)(low >> 32), 0, negative, scale);
                case 6: return new decimal((int)low, (int)(low >> 32), (int)(Next() >> 32 + Next(32)), negative, scale);
                default: return new decimal((int)low, (int)(low >> 32) >> Next(32), 0, negative, (byte)Next(10));
            }
        }

        // The same number with another scale, the next one, or its negative.
        public decimal Near(decimal value) => Next(4) switch
        {
            0 => value / 1.000000000000000000000000000m,
            1 => Math.Abs(value) < 1_000_000m ? value * 1.000m : value,
            2 => Math.Abs(value) < 1_000_000m ? value + 0.0000000001m : value,
            _ => -value,
        };
    }

    private struct Mixer
    {
        private ulong _value;

        public readonly int Value => (int)(_value ^ _value >> 32);

        public void Add(long value) => _value = (_value ^ (ulong)value) * 0x100000001B3 + 0x9E3779B97F4A7C15;

        // All bits, so that 1.10 is not 1.1.
        public void Add(decimal value)
        {
            Span<int> bits = stackalloc int[4];
            decimal.GetBits(value, bits);
            foreach (int part in bits) Add((long)part);
        }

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
