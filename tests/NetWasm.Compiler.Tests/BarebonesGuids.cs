// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Text.Unicode;

namespace NetWasm.Compiler.Tests.BarebonesPrograms;

// Compiled into the tests, and as a barebones program: both return the same. The low two bits of the input choose what runs, and the
// others its values.
internal static class BarebonesGuids
{
    private const int ValuesPerInput = 8;

    public static int Run(int input)
    {
        var values = new Values((ulong)input * 0x9E3779B97F4A7C15);
        var result = new Mixer();
        for (int i = 0; i < ValuesPerInput; i++)
        {
            switch (input & 3)
            {
                case 0: Made(ref values, ref result); break;
                case 1: Compared(ref values, ref result); break;
                case 2: Written(values.Guid(), ref result); break;
                default: Read(ref values, ref result); break;
            }
        }
        return result.Value;
    }

    private static void Made(ref Values values, ref Mixer result)
    {
        Guid value = values.Guid();
        Span<byte> bytes = stackalloc byte[17];
        result.Add(value.TryWriteBytes(bytes) ? 1 : 0);
        result.Add(bytes[..16]);
        result.Add(new Guid(bytes[..16]) == value ? 1 : 0);
        result.Add(value.TryWriteBytes(bytes, true, out int length) ? length : 0);
        result.Add(bytes[..16]);
        result.Add(new Guid(bytes[..16], true) == value ? 1 : 0);
        result.Add(value.TryWriteBytes(bytes[..15], false, out length) ? length : -1);
        result.Add(value.Version * 100 + value.Variant);
        result.Add(value.GetHashCode());
        result.Add(new Guid(values.Next(int.MaxValue), (short)values.Next(70000), (short)values.Next(70000), 1, 2, 3, 4, 5, 6, 7, (byte)values.Next(300)).GetHashCode());
        result.Add(new Guid((uint)values.Next(int.MaxValue), (ushort)values.Next(70000), (ushort)values.Next(70000), 9, 8, 3, 4, 5, 6, 7, 255).GetHashCode());
        result.Add(value != Guid.Empty ? 1 : 0);
        result.Add(value == Guid.AllBitsSet ? 1 : 0);
    }

    private static void Compared(ref Values values, ref Mixer result)
    {
        Guid first = values.Guid();
        Guid second = values.Next(3) == 0 ? values.Guid() : values.Near(first);
        result.Add(first.CompareTo(second));
        result.Add(second.CompareTo(first));
        result.Add((first < second ? 1 : 0) + (first <= second ? 2 : 0) + (first > second ? 4 : 0) + (first >= second ? 8 : 0));
        result.Add((first == second ? 1 : 0) + (first.Equals(second) ? 2 : 0) + (first != second ? 4 : 0));
    }

    private static void Written(Guid value, ref Mixer result)
    {
        Span<char> text = stackalloc char[100];
        Span<byte> utf8 = stackalloc byte[100];
        ReadOnlySpan<char> formats = "DNBPXdnbpx";
        for (int i = 0; i < formats.Length; i++)
        {
            result.Add(value.TryFormat(text, out int length, formats.Slice(i, 1)) ? length : -1);
            result.Add(text[..length]);
            result.Add(Guid.ParseExact(text[..length], formats.Slice(i, 1)) == value ? 1 : 0);
            result.Add(Guid.Parse(text[..length]) == value ? 1 : 0);
            result.Add(value.TryFormat(utf8, out length, formats.Slice(i, 1)) ? length : -1);
            result.Add(utf8[..length]);
            result.Add(Guid.Parse(utf8[..length]) == value ? 1 : 0);
            result.Add(value.TryFormat(utf8[..(length - 1)], out _, formats.Slice(i, 1)) ? 1 : 0);
        }
        result.Add(text.TryWrite($"[{value}|{value:B}]", out int written) ? written : -1);
        result.Add(text[..written]);
        result.Add(Utf8.TryWrite(utf8, $"{value:N}/{value}", out written) ? written : -1);
        result.Add(utf8[..written]);
        result.Add(value.TryFormat(text, out written) ? written : -1);
        result.Add(text[..written]);
    }

    // A text in one of the five formats, in some of its capitals, with a change in most of them.
    private static void Read(ref Values values, ref Mixer result)
    {
        Span<char> text = stackalloc char[80];
        Span<byte> utf8 = stackalloc byte[80];
        ReadOnlySpan<char> formats = "DNBPX";
        int format = values.Next(formats.Length);
        values.Guid().TryFormat(text[1..], out int length, formats.Slice(format, 1));
        text[0] = ' ';
        text[length + 1] = ' ';
        for (int i = 1; i <= length; i++)
        {
            if (text[i] >= 'a' && text[i] <= 'f' && values.Next(4) == 0) text[i] -= (char)32;
        }
        ReadOnlySpan<char> changes = "0123456789abcdefABCDEFxX+-{}(), g\0";
        for (int i = values.Next(4); i > 0; i--) text[1 + values.Next(length)] = changes[values.Next(changes.Length)];
        int start = values.Next(4) == 0 ? 0 : 1, end = values.Next(4) == 0 ? length + 2 : values.Next(10) == 0 ? length : length + 1;
        // Spaces inside the format X are the one difference, which the guide names.
        if (format == 4 && text[1..(length + 1)].Contains(' ')) return;
        text = text[start..end];
        for (int i = 0; i < text.Length; i++) utf8[i] = (byte)text[i];
        result.Add(Guid.TryParse(text, out Guid value) ? 1 : 0);
        result.Add(value.GetHashCode());
        result.Add(Guid.TryParse(utf8[..text.Length], out value) ? 1 : 0);
        result.Add(value.GetHashCode());
        for (int i = 0; i < formats.Length; i++)
        {
            result.Add(Guid.TryParseExact(text, formats.Slice(i, 1), out value) ? 1 : 0);
            result.Add(value.GetHashCode());
        }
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

        public Guid Guid()
        {
            int kind = Next(12);
            if (kind == 0) return System.Guid.Empty;
            if (kind == 1) return System.Guid.AllBitsSet;
            Span<byte> bytes = stackalloc byte[16];
            for (int i = 0; i < bytes.Length; i++) bytes[i] = (byte)(kind == 2 ? Next(3) : Next(256));
            return new Guid(bytes);
        }

        // The same but for one byte, or the same.
        public Guid Near(Guid value)
        {
            Span<byte> bytes = stackalloc byte[16];
            value.TryWriteBytes(bytes);
            bytes[Next(16)] ^= (byte)(Next(2) << Next(8));
            return new Guid(bytes);
        }
    }

    private struct Mixer
    {
        private ulong _value;

        public readonly int Value => (int)(_value ^ _value >> 32);

        public void Add(long value) => _value = (_value ^ (ulong)value) * 0x100000001B3 + 0x9E3779B97F4A7C15;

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
