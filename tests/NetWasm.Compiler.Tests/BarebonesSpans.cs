// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Runtime.InteropServices;

namespace NetWasm.Compiler.Tests.BarebonesPrograms;

// Programs that use spans, whose results are the same in C# on .NET and in barebones C#. Desktop .NET runs this file as part of the
// tests, and BarebonesLibraryCompilationTests compiles it as a barebones program.
internal static class BarebonesSpans
{
    public const int Count = 15;

    private static readonly string[] s_texts =
        ["", "a", "one", "one two", "two", "two one", "onetwo", "net", "wasm", "netwasm", "net wasm", "\u00e9t\u00e9", "o\0e", "aa", "aaa", "b"];

    private struct Pair
    {
        public int First;
        public long Second;
    }

    private class Shape { public int Sides; }
    private sealed class Square : Shape { }

    // The low 4 bits choose the program, and the next 4 and the 4 after those are its values.
    public static int Run(int input)
    {
        int first = input >> 4 & 15;
        int second = input >> 8 & 15;
        return (input & 15) switch
        {
            0 => Slices(first, second),
            1 => Bytes(first),
            2 => s_texts[first].AsSpan().SequenceEqual(s_texts[second]) ? 1 : 0,
            3 => Ends(s_texts[first], s_texts[second]),
            4 => Ranges(first, second),
            5 => Moves(first, second),
            6 => Fills(first, second),
            7 => Stack(first, second),
            8 => References(first, second),
            9 => Constants(first, second),
            10 => NewText(s_texts[first], second),
            11 => Pairs(first, second),
            12 => OfOne(first, second),
            13 => Types(first, second),
            14 => Changed(first, second),
            _ => -1,
        };
    }

    private static int Sum(ReadOnlySpan<int> values)
    {
        int sum = 0;
        foreach (int value in values) sum = sum * 3 + value;
        return sum;
    }

    private static int Slices(int start, int length)
    {
        int[] values = new int[32];
        for (int i = 0; i < values.Length; i++) values[i] = i * i;
        Span<int> all = values;
        return Sum(all.Slice(start, length)) ^ Sum(values.AsSpan(start)) ^ Sum(values.AsSpan(start, length)) ^ all.Slice(start).Length;
    }

    private static int Bytes(int index)
    {
        ReadOnlySpan<byte> text = "sixteen bytes \u00e9"u8;
        int sum = 0;
        foreach (byte value in text) sum += value;
        return sum * 256 + text[index] + (text.IsEmpty ? 1 : 0) + (text[..index].StartsWith("six"u8) ? 2 : 0) + text.Length;
    }

    private static int Ends(string text, string other) =>
        (text.AsSpan().StartsWith(other) ? 1 : 0) + (text.AsSpan().EndsWith(other) ? 2 : 0);

    private static int Ranges(int first, int second)
    {
        ReadOnlySpan<char> text = "0123456789abcdefghijklmnopqrstuv";
        ReadOnlySpan<char> part = text[first..^second];
        Range range = first..(first + second);
        Index end = ^1;
        return part.Length * 1000 + part[0] + part[^1] + text[range].Length + text[end] + range.End.Value + (end.IsFromEnd ? 1 : 0);
    }

    // The two parts overlap in either direction.
    private static int Moves(int from, int to)
    {
        Span<int> values = new int[32];
        for (int i = 0; i < values.Length; i++) values[i] = i;
        values.Slice(from, 16).CopyTo(values[to..]);
        bool fits = values.Slice(from).TryCopyTo(values[to..]);
        return Sum(values) * 2 + (fits ? 1 : 0);
    }

    private static int Fills(int first, int second)
    {
        Span<int> numbers = new int[20];
        Span<byte> bytes = new byte[20];
        Span<Pair> pairs = new Pair[20];
        numbers.Slice(first, 4).Fill(second);
        numbers.Slice(second, 2).Clear();
        bytes.Fill((byte)second);
        bytes.Slice(first).Clear();
        pairs.Fill(new Pair { First = first, Second = second });
        pairs[first..].Clear();
        int sum = Sum(numbers);
        foreach (byte value in bytes) sum = sum * 5 + value;
        foreach (ref Pair pair in pairs) sum = sum * 7 + pair.First + (int)pair.Second;
        return sum;
    }

    private static int Stack(int length, int value)
    {
        Span<int> values = stackalloc int[length];
        for (int i = 0; i < values.Length; i++) values[i] = value + i;
        Span<short> three = [1, (short)value, 3];
        return Sum(values) + three[1] * three.Length;
    }

    private static int References(int first, int second)
    {
        Span<string> texts = new string[16];
        s_texts.AsSpan().CopyTo(texts);
        texts.Slice(first, 1).Clear();
        texts[second] = "last";
        int sum = 0;
        foreach (string? text in texts) sum = sum * 3 + (text == null ? 0 : text.Length + 1);
        return sum;
    }

    private static int Constants(int first, int second)
    {
        ReadOnlySpan<int> primes = [2, 3, 5, 7, 11, 13, 17, 19, 23, 29, 31, 37, 41, 43, 47, 53];
        ReadOnlySpan<long> large = [1L << 40, -1L << 40];
        return primes[first] * primes[second] + (int)(large[first & 1] >> 38);
    }

    private static int NewText(string text, int length)
    {
        ReadOnlySpan<char> part = text.AsSpan(0, length < text.Length ? length : text.Length);
        string copy = new string(part);
        return (copy == text ? 100 : 0) + copy.Length + (copy.Length > 1 ? copy[1] : 0);
    }

    private static int Pairs(int first, int second)
    {
        Span<(int Left, string Right)> pairs = new (int, string)[4];
        pairs[first & 3] = (second, s_texts[second]);
        pairs[second & 3].Left += 3;
        int sum = 0;
        foreach (var (left, right) in pairs) sum = sum * 11 + left + (right == null ? 0 : right.Length);
        return sum;
    }

    private static int OfOne(int first, int second)
    {
        int value = first;
        Span<int> one = MemoryMarshal.CreateSpan(ref value, 1);
        one[0] += second;
        Span<int> same = new Span<int>(ref value);
        same[0] *= 2;
        return value + (one == same ? 100 : 0) + (one == Span<int>.Empty ? 1000 : 0) + MemoryMarshal.GetReference(same);
    }

    private static int Types(int first, int second)
    {
        Shape shape = first < 8 ? new Square { Sides = 4 } : new Shape { Sides = 3 };
        object[] array = second < 8 ? new string[1] : new object[1];
        return shape.Sides * 100 + (shape.GetType() == typeof(Square) ? 1 : 0) + (shape.GetType() != typeof(Shape) ? 2 : 0) +
            (array.GetType() == typeof(string[]) ? 4 : 0) + (array.GetType() != typeof(object[]) ? 8 : 0) +
            1000 * MaybeType(second % 3 == 0 ? null : shape);
    }

    // A null is of no type.
    private static int MaybeType(Shape? shape)
    {
        int sum = shape?.GetType() == typeof(Square) ? 1 : 0;
        if (shape?.GetType() != typeof(Square)) sum += 2;
        sum += shape?.GetType() == typeof(Shape) ? 4 : 0;
        return sum * 2 + (shape != null && IsSquare(shape) ? 1 : 0) + (MaybeSquare(shape) ? 1000 : 0);
    }

    private static bool IsSquare<T>(T shape) => shape!.GetType() == typeof(Square);

    private static bool MaybeSquare<T>(T shape) => shape?.GetType() == typeof(Square);

    // An array of strings is a read-only span of objects.
    private static int Changed(int first, int second)
    {
        ReadOnlySpan<object> objects = s_texts;
        ReadOnlySpan<object> derived = ReadOnlySpan<object>.CastUp<string>(s_texts);
        return objects.Length + (objects[first] == (object)s_texts[second] ? 100 : 0) + (derived == objects ? 1000 : 0);
    }
}
