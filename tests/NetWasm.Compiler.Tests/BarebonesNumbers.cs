// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Globalization;
using System.Text.Unicode;

#pragma warning disable CA1305 // The barebones library writes and reads numbers in one way.

namespace NetWasm.Compiler.Tests.BarebonesPrograms;

// Programs that write and read the text of numbers, whose results are the same in C# on .NET and in barebones C#. Desktop .NET runs
// this file as part of the tests, and BarebonesLibraryCompilationTests compiles it as a barebones program.
internal static class BarebonesNumbers
{
    public const int Count = 15;

    private static readonly long[] s_values =
        [0, 1, -1, 9, 10, -10, 99, 100, 127, -128, 255, 32767, -32768, 65535, 99999, 1234567890,
        int.MaxValue, int.MinValue, uint.MaxValue, 4294967296, -4294967297, 9999999999, 10000000000, 999999999999999999,
        1000000000000000000, long.MaxValue, long.MinValue, long.MinValue + 1, 0x7F, 0xABCDEF, 42, -42];

    private static readonly string[] s_formats = ["", "D", "d", "D5", "D12", "G", "g", "G0", "X", "x", "X4", "x12", "B", "b8", "D0", "X0"];

    private static readonly string[] s_texts =
        ["", "0", "-0", "+0", "7", "-7", "+7", "--7", "- 7", " 7", "7 ", "\t\n 7 \r\v\f", "7\0", "7 \0\0", "7\0 ", "7a", "a", "A", "ff", "FF", "-ff",
        "0x1F", "127", "128", "-128", "-129", "255", "256", "32767", "32768", "-32768", "-32769", "65535", "65536", "2147483647", "2147483648",
        "-2147483648", "-2147483649", "4294967295", "4294967296", "9223372036854775807", "9223372036854775808", "-9223372036854775808",
        "-9223372036854775809", "18446744073709551615", "18446744073709551616", "18446744073709551625", "99999999999999999999999999", "000000000000000000000000000012",
        "FFFFFFFF", "100000000", "0FFFFFFFF", "FFFFFFFFFFFFFFFF", "10000000000000000", "1010", "11111111", "111111111", "1,000", "1.0", "1e3", "(7)", "7-", "\u00a07", " "];

    private static readonly double[] s_numbers =
        [0, -0.0, 1, -1, 0.5, 1.5, 2.5, 0.1, 0.2, 0.3, 1e15, 1e16, 1e17, 1e21, 1e22, 1e23, 123456789012345680, 9007199254740993, double.Epsilon,
        double.MaxValue, double.MinValue, 2.2250738585072014E-308, double.NaN, 3.14159265358979, 2.718281828459045, 9.5, 99.5, 0.05, 0.005,
        0.00001, 0.0001, 0.001, 9.995, 999999.5, 4.5, -1.005, 1e100, 0.95, 0.995, 8.5, 1e-7, 1.1, 2.2, 100, 1000000, 16777217, 3.4e38,
        1.4e-45, 0.125, 0.375, 65536, 1 / 3.0, 2 / 3.0, 1e-5, 1e5, 12345.678, -98765.4321, 1e-100, 5e-320, 4096, 1e10, 0.7, 0.07, 7e7];

    private static readonly string[] s_floatingFormats = ["F2", "G5", "E3", "F0", "g", "e", "F10", "R"];

    private static readonly string[] s_floatingTexts =
        ["", "0", "-0", "1", "1.5", "1.", ".", ".5", "-.5", "+.5e1", "1e", "1e+", "1e5", "1E-5", "1e5x", "1,234.5", "1,,2", "1,", ",1", "1.2,3",
        "  1.5  ", "\t1\n", "1\0", "1\0 ", "00", "-7.25", "NaN", "-nan", " NaN ", "Inf", "Infinityx", "1e400", "-1e400", "1e-400",
        "4.9e-324", "2.4703282292062327e-324", "2.4703282292062328e-324", "1.7976931348623157e308", "1.7976931348623159e308",
        "1e99999999999999", "0e99999999999", "9007199254740993", "9007199254740993.00000000000000000001", "1_0", "--1", "1-", "1e1.5",
        "- 1", "00000000000001.50000", "2.2250738585072011e-308", "16777217", "16777217.0000001", "3.4028235677973366e38",
        "7.006492321624085e-46", "7.0064923216240862e-46", "e5", "-", "0.1", "123456789012345678901234567890", "3.14159265358979323846",
        "1e22", "1e23", "0.000001", "8.41e21"];

    // The low 4 bits choose the program, and the next 8 are its values.
    public static int Run(int input)
    {
        int first = input >> 4 & 15;
        int second = input >> 8 & 15;
        int value = input >> 4;
        return (input & 15) switch
        {
            0 => Written(s_values[value & 31]),
            1 => WrittenAsUtf8(s_values[value & 31]),
            2 => Formatted(s_values[first], s_formats[second]) ^ Formatted(s_values[first + 16], s_formats[second]),
            3 => Read(s_texts[value & 63], NumberStyles.Integer),
            4 => Read(s_texts[value & 63], NumberStyles.HexNumber),
            5 => Read(s_texts[value & 63], (value >> 6) switch { 0 => NumberStyles.None, 1 => NumberStyles.AllowLeadingWhite, 2 => NumberStyles.AllowHexSpecifier, _ => NumberStyles.BinaryNumber }),
            6 => ReadUtf8(value & 31),
            7 => TooSmall(s_values[value & 31], value >> 5),
            8 => Interpolated(value),
            9 => InterpolatedAsUtf8(value),
            10 => WrittenFloating(s_numbers[value & 63], value >> 6),
            11 => FormattedFloating(s_numbers[value & 63], s_floatingFormats[value >> 6]) ^ FormattedFloating(s_numbers[value & 63], s_floatingFormats[(value >> 6) + 4]),
            12 => ReadFloating(s_floatingTexts[value & 63], (value >> 6) switch { 0 => NumberStyles.Float | NumberStyles.AllowThousands, 1 => NumberStyles.Float, 2 => NumberStyles.AllowDecimalPoint, _ => NumberStyles.None }),
            13 => RoundTrip(s_numbers[value & 63], value >> 6),
            14 => Drawn(value),
            _ => -1,
        };
    }

    private static int Add(int hash, bool written, ReadOnlySpan<char> text, int length)
    {
        hash = hash * 31 + (written ? length : -1);
        foreach (char character in text[..length]) hash = hash * 31 + character;
        return hash;
    }

    private static int Written(long value)
    {
        Span<char> text = stackalloc char[40];
        int hash = Add(0, value.TryFormat(text, out int length), text, length);
        hash = Add(hash, ((ulong)value).TryFormat(text, out length), text, length);
        hash = Add(hash, ((int)value).TryFormat(text, out length), text, length);
        hash = Add(hash, ((uint)value).TryFormat(text, out length), text, length);
        hash = Add(hash, ((short)value).TryFormat(text, out length), text, length);
        hash = Add(hash, ((ushort)value).TryFormat(text, out length), text, length);
        hash = Add(hash, ((sbyte)value).TryFormat(text, out length), text, length);
        hash = Add(hash, ((byte)value).TryFormat(text, out length), text, length);
        return Add(hash, ((nint)(int)value).TryFormat(text, out length), text, length);
    }

    private static int WrittenAsUtf8(long value)
    {
        Span<byte> text = stackalloc byte[40];
        Span<char> characters = stackalloc char[40];
        int hash = 0;
        for (int kind = 0; kind < 5; kind++)
        {
            int length;
            bool written = kind switch
            {
                0 => value.TryFormat(text, out length),
                1 => ((uint)value).TryFormat(text, out length),
                2 => ((byte)value).TryFormat(text, out length),
                3 => ((int)value).TryFormat(text, out length, "x"),
                _ => value.TryFormat(text, out length, "D21"),
            };
            for (int i = 0; i < length; i++) characters[i] = (char)text[i];
            hash = Add(hash, written, characters, length);
        }
        return hash;
    }

    private static int Formatted(long value, string format)
    {
        Span<char> text = stackalloc char[80];
        int hash = Add(0, value.TryFormat(text, out int length, format), text, length);
        hash = Add(hash, ((ulong)value).TryFormat(text, out length, format), text, length);
        hash = Add(hash, ((int)value).TryFormat(text, out length, format), text, length);
        hash = Add(hash, ((uint)value).TryFormat(text, out length, format), text, length);
        hash = Add(hash, ((short)value).TryFormat(text, out length, format), text, length);
        return Add(hash, ((sbyte)value).TryFormat(text, out length, format), text, length);
    }

    private static int Read(string text, NumberStyles style)
    {
        int hash = int.TryParse(text, style, null, out int number) ? 1 : 0;
        hash = hash * 31 + number;
        hash = hash * 31 + (uint.TryParse(text, style, null, out uint unsigned) ? 1 : 0);
        hash = hash * 31 + (int)unsigned;
        hash = hash * 31 + (long.TryParse(text, style, null, out long large) ? 1 : 0);
        hash = hash * 31 + (int)(large ^ large >> 32);
        hash = hash * 31 + (ulong.TryParse(text, style, null, out ulong largest) ? 1 : 0);
        hash = hash * 31 + (int)(largest ^ largest >> 32);
        hash = hash * 31 + (short.TryParse(text, style, null, out short small) ? 1 : 0);
        hash = hash * 31 + small;
        hash = hash * 31 + (sbyte.TryParse(text, style, null, out sbyte smallest) ? 1 : 0);
        hash = hash * 31 + smallest;
        hash = hash * 31 + (byte.TryParse(text, style, null, out byte unsignedSmallest) ? 1 : 0);
        return hash * 31 + unsignedSmallest;
    }

    private static int ReadUtf8(int value)
    {
        Span<byte> text = stackalloc byte[24];
        s_values[value].TryFormat(text, out int length);
        int hash = long.Parse(text[..length]) == s_values[value] ? 1 : 0;
        hash = hash * 31 + (int.TryParse(text[..length], out int number) ? 1 : 0);
        hash = hash * 31 + number + int.Parse(" -12 "u8) + int.Parse("34");
        return hash * 31 + int.Parse("FFFFFFFE", NumberStyles.HexNumber);
    }

    private static int TooSmall(long value, int size)
    {
        Span<char> text = stackalloc char[40];
        bool written = value.TryFormat(text[..(size + 1)], out int length);
        return Add(written ? 1 : 0, ((int)value).TryFormat(text[..(size + 2)], out int next, "X"), text, next) * 31 + length;
    }

    private static int Interpolated(int value)
    {
        Span<char> text = stackalloc char[64];
        int number = value - 128;
        bool written = text.TryWrite($"{number} of {number * 1000L,12}, {value:x4}|{(byte)value,-6}|{'\u00e9'}{value > 9}: {"text"},{"right",7}", out int length);
        int hash = Add(0, written, text, length);
        written = text[..(value & 31)].TryWrite($"{number}{value * 0.25:F1}{"end".AsSpan(),5}", out length);
        return Add(hash, written, text, length);
    }

    private static int InterpolatedAsUtf8(int value)
    {
        Span<byte> text = stackalloc byte[80];
        Span<char> characters = stackalloc char[80];
        int number = value - 128;
        char character = (char)(value * 200);
        bool written = Utf8.TryWrite(text, $"\u20ac{number} {(ulong)value * 1000,-12}\ud83d\ude00{character}{(nint)number}|{"\u00e9t\u00e9",5}|{"bytes"u8}{value / 8.0}{value == 7}", out int length);
        for (int i = 0; i < length; i++) characters[i] = (char)text[i];
        int hash = Add(0, written, characters, length);
        written = Utf8.TryWrite(text[..(value & 15)], $"\u20ac{number:D3}{"\ud800"}", out length);
        for (int i = 0; i < length; i++) characters[i] = (char)text[i];
        return Add(hash, written, characters, length);
    }

    private static int WrittenFloating(double value, int size)
    {
        Span<char> text = stackalloc char[40];
        Span<byte> bytes = stackalloc byte[40];
        int hash = Add(0, value.TryFormat(text, out int length), text, length);
        hash = Add(hash, ((float)Math.Clamp(value, float.MinValue, float.MaxValue)).TryFormat(text, out length), text, length);
        hash = hash * 31 + (value.TryFormat(bytes[..(size * 4 + 3)], out length) ? length : -1);
        return hash;
    }

    private static int FormattedFloating(double value, string format)
    {
        Span<char> text = stackalloc char[400];
        int hash = Add(0, value.TryFormat(text, out int length, format), text, length);
        return Add(hash, ((float)Math.Clamp(value, float.MinValue, float.MaxValue)).TryFormat(text, out length, format), text, length);
    }

    private static int ReadFloating(string text, NumberStyles style)
    {
        int hash = double.TryParse(text, style, null, out double number) ? 1 : 0;
        hash = Hash(hash, number) * 31 + (float.TryParse(text, style, null, out float single) ? 1 : 0);
        return hash * 31 + BitConverter.SingleToInt32Bits(single);
    }

    private static int RoundTrip(double value, int change)
    {
        Span<byte> text = stackalloc byte[40];
        double next = BitConverter.Int64BitsToDouble(BitConverter.DoubleToInt64Bits(value) ^ change);
        next.TryFormat(text, out int length);
        return Hash(length, double.Parse(text[..length])) + (double.IsNaN(next) || double.Parse(text[..length]) == next ? 1 : 0);
    }

    private static int Hash(int hash, double number)
    {
        long bits = BitConverter.DoubleToInt64Bits(number);
        return hash * 31 + (int)(bits ^ bits >> 32);
    }

    private static int Drawn(int value)
    {
        var random = new Random(value == 0 ? int.MinValue : value * 7919 - 1000000);
        int hash = random.Next();
        hash = hash * 31 + random.Next(100) + random.Next(-50, value + 1);
        hash = hash * 31 + random.Next(int.MinValue, int.MaxValue);
        hash = Hash(hash, random.NextDouble());
        hash = hash * 31 + BitConverter.SingleToInt32Bits(random.NextSingle());
        hash = Hash(hash, (double)random.NextInt64());
        hash = Hash(hash, (double)random.NextInt64(1000000007)) + (int)random.NextInt64(-value - 1, value) + (int)random.NextInt64(1);
        Span<byte> bytes = stackalloc byte[9];
        random.NextBytes(bytes);
        random.Shuffle(bytes[..^1]);
        foreach (byte drawn in bytes) hash = hash * 31 + drawn;
        return hash;
    }
}
