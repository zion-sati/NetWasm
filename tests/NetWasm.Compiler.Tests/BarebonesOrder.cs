// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;

#pragma warning disable CA1870 // The barebones library has no SearchValues.

namespace NetWasm.Compiler.Tests.BarebonesPrograms;

// Programs that search and sort, whose results are the same in C# on .NET and in barebones C#. Desktop .NET runs this file as part
// of the tests, and BarebonesLibraryCompilationTests compiles it as a barebones program.
internal static class BarebonesOrder
{
    public const int Count = 15;

    private static readonly int[] s_lengths = [0, 1, 2, 3, 5, 15, 16, 17, 31, 40, 64, 100, 129, 200, 300, 500];
    private static readonly double[] s_doubles =
        [0d, -0d, double.NaN, 1.5, -1.5, double.PositiveInfinity, double.NegativeInfinity, double.Epsilon, double.MaxValue, 2, 3, -2];

    private enum Small : sbyte { Low = -3, High = 100 }
    private enum Large : ulong { Low = 1, High = ulong.MaxValue }

    // Elements of the same key differ in Id, so a test sees which one came first.
    private struct Entry : IComparable<Entry>
    {
        public int Key;
        public int Id;
        public readonly int CompareTo(Entry other) => Key.CompareTo(other.Key);
    }

    private sealed class Node : IComparable<Node>
    {
        public int Key;
        public int Id;
        public int CompareTo(Node? other) => other == null ? 1 : Key - other.Key;
    }

    private struct ByIdDown : IComparer<Entry>
    {
        public int Factor;
        public readonly int Compare(Entry x, Entry y) => (y.Id * Factor % 11).CompareTo(x.Id * Factor % 11);
    }

    // The low 4 bits choose the program, and the next 4 and the 4 after those are its values.
    public static int Run(int input)
    {
        int first = input >> 4 & 15;
        int second = input >> 8 & 15;
        int length = s_lengths[second];
        return (input & 15) switch
        {
            0 => Integers(first, length),
            1 => Doubles(first, length),
            2 => Entries(first, length),
            3 => WithComparer(first, length),
            4 => Pairs(first, length),
            5 => Objects(first, length),
            6 => Bytes(first, length),
            7 => Enums(first, length),
            8 => Halves(first, length),
            9 => Search(first, second),
            10 => SearchParts(first, second),
            11 => Compare(first, second),
            12 => Arrays(first, second),
            13 => Floats(first, length),
            14 => Orders(first, second),
            _ => -1,
        };
    }

    // The same numbers on every run.
    private static uint Next(ref uint state) => state = state * 1664525 + 1013904223;

    private static int Hash(int hash, int value) => hash * 31 + value;

    private static int Integers(int seed, int length)
    {
        uint state = (uint)seed;
        int[] values = new int[length];
        for (int i = 0; i < length; i++) values[i] = seed < 8 ? (int)Next(ref state) : seed < 12 ? i * (seed - 9) : (int)(Next(ref state) >> 28);
        values.AsSpan().Sort();
        int hash = 0;
        foreach (int value in values) hash = Hash(hash, value);
        return hash;
    }

    private static int Doubles(int seed, int length)
    {
        uint state = (uint)seed;
        double[] values = new double[length];
        for (int i = 0; i < length; i++) values[i] = s_doubles[(int)((Next(ref state) >> 8) % (uint)(seed + 1) % s_doubles.Length)];
        Array.Sort(values);
        int hash = 0;
        foreach (double value in values)
        {
            long bits = double.IsNaN(value) ? 7 : BitConverter.DoubleToInt64Bits(value);
            hash = Hash(hash, (int)bits ^ (int)(bits >> 32));
        }
        return hash;
    }

    private static int Floats(int seed, int length)
    {
        uint state = (uint)seed;
        float[] keys = new float[length];
        int[] items = new int[length];
        for (int i = 0; i < length; i++) (keys[i], items[i]) = ((float)s_doubles[(int)((Next(ref state) >> 8) % (uint)(seed + 1) % s_doubles.Length)], i);
        Array.Sort(keys, items);
        int hash = 0;
        foreach (int item in items) hash = Hash(hash, item);
        return hash;
    }

    private static Entry[] MakeEntries(int seed, int length)
    {
        uint state = (uint)seed;
        Entry[] entries = new Entry[length];
        for (int i = 0; i < length; i++) entries[i] = new Entry { Key = (int)(Next(ref state) >> 8) % (seed * 3 + 1), Id = i };
        return entries;
    }

    private static int Entries(int seed, int length)
    {
        Entry[] entries = MakeEntries(seed, length);
        entries.AsSpan().Sort();
        int hash = 0;
        foreach (Entry entry in entries) hash = Hash(hash, entry.Id);
        return hash;
    }

    private static int WithComparer(int seed, int length)
    {
        Entry[] entries = MakeEntries(seed, length);
        entries.AsSpan().Sort(new ByIdDown { Factor = seed + 1 });
        int hash = 0;
        foreach (Entry entry in entries) hash = Hash(hash, entry.Id);
        int[] items = new int[length];
        for (int i = 0; i < length; i++) items[i] = i;
        entries.AsSpan().Sort(items.AsSpan(), new ByIdDown { Factor = seed + 3 });
        foreach (int item in items) hash = Hash(hash, item);
        return hash;
    }

    private static int Pairs(int seed, int length)
    {
        uint state = (uint)seed;
        int[] keys = new int[length];
        long[] items = new long[length];
        for (int i = 0; i < length; i++) (keys[i], items[i]) = ((int)(Next(ref state) >> 8) % (seed + 2), i);
        keys.AsSpan().Sort(items.AsSpan());
        int hash = 0;
        foreach (long item in items) hash = Hash(hash, (int)item);
        return hash;
    }

    private static int Objects(int seed, int length)
    {
        uint state = (uint)seed;
        Node[] nodes = new Node[length];
        for (int i = 0; i < length; i++)
        {
            int key = (int)(Next(ref state) >> 8) % (seed + 2);
            nodes[i] = key == 1 && seed > 7 ? null! : new Node { Key = key, Id = i };
        }
        Array.Sort(nodes);
        int hash = 0;
        // Which of two equal elements comes first is .NET's choice too, but not in an array with null.
        foreach (Node node in nodes) hash = Hash(hash, node == null ? -1 : seed > 7 ? node.Key : node.Id);
        return hash;
    }

    private static int Bytes(int seed, int length)
    {
        uint state = (uint)seed;
        Span<byte> values = stackalloc byte[512];
        Span<sbyte> signed = stackalloc sbyte[512];
        for (int i = 0; i < length; i++) values[i] = (byte)(signed[i] = (sbyte)(Next(ref state) >> 13));
        values[..length].Sort();
        signed[..length].Sort();
        int hash = 0;
        for (int i = 0; i < length; i++) hash = Hash(hash, values[i] * 256 + signed[i]);
        return hash;
    }

    private static int Halves(int seed, int length)
    {
        uint state = (uint)seed;
        int hash = 0;
        Span<short> shorts = stackalloc short[512];
        Span<char> characters = stackalloc char[512];
        Span<ulong> longs = stackalloc ulong[512];
        for (int i = 0; i < length; i++)
        {
            shorts[i] = (short)(Next(ref state) >> 13);
            characters[i] = (char)(Next(ref state) >> 14);
            longs[i] = (ulong)Next(ref state) << 32 | Next(ref state);
        }
        shorts[..length].Sort();
        characters[..length].Sort();
        longs[..length].Sort();
        for (int i = 0; i < length; i++) hash = Hash(hash, shorts[i] + characters[i] + (int)(longs[i] >> 30));
        return hash;
    }

    private static int Enums(int seed, int length)
    {
        uint state = (uint)seed;
        Span<Small> small = stackalloc Small[512];
        Span<Large> large = stackalloc Large[512];
        for (int i = 0; i < length; i++)
        {
            small[i] = (Small)(sbyte)(Next(ref state) >> 13);
            large[i] = (Large)((ulong)Next(ref state) << 32 | Next(ref state));
        }
        small[..length].Sort();
        large[..length].Sort();
        int hash = 0;
        for (int i = 0; i < length; i++) hash = Hash(hash, (int)small[i] + (int)((ulong)large[i] >> 30));
        return hash;
    }

    private static int Search(int first, int second)
    {
        ReadOnlySpan<char> text = "netwasm and barebones C# without a runtime";
        char value = (char)('a' + first), other = (char)('a' + second);
        int hash = text.IndexOf(value);
        hash = Hash(hash, text.LastIndexOf(value));
        hash = Hash(hash, text.IndexOfAny(value, other));
        hash = Hash(hash, text.Count(value));
        hash = Hash(hash, text.Contains(other) ? 1 : 0);
        hash = Hash(hash, text[first..].IndexOfAnyExcept(text[first]));
        Span<char> copy = stackalloc char[64];
        text.CopyTo(copy);
        copy[..text.Length].Replace(value, other);
        hash = Hash(hash, copy[..text.Length].Count(other));
        ReadOnlySpan<double> numbers = s_doubles;
        hash = Hash(hash, numbers.IndexOf(s_doubles[first % s_doubles.Length]));
        return Hash(hash, numbers.LastIndexOf(s_doubles[second % s_doubles.Length]));
    }

    private static int SearchParts(int first, int second)
    {
        ReadOnlySpan<byte> text = "abababbabaabbbabab"u8;
        ReadOnlySpan<byte> part = text.Slice(first, second % 3);
        int hash = text.IndexOf(part);
        hash = Hash(hash, text.LastIndexOf(part));
        hash = Hash(hash, text[second..].IndexOf("ba"u8));
        hash = Hash(hash, text.IndexOf("abc"u8));
        hash = Hash(hash, "b"u8.IndexOf(text));
        hash = Hash(hash, "a1 b2"u8.IndexOfAny("0123456789"u8));
        return Hash(hash, text.IndexOfAny(part));
    }

    private static int Compare(int first, int second)
    {
        ReadOnlySpan<int> values = [1, 2, 3, 2, 1, 2, 3, 4, 1, 2, 0, 5, 1, 2, 3, 2, 1];
        int hash = Math.Sign(values[first..].SequenceCompareTo(values[second..]));
        ReadOnlySpan<int> sorted = [1, 3, 5, 7, 9, 11, 13, 15];
        hash = Hash(hash, sorted.BinarySearch(first));
        hash = Hash(hash, sorted[..(second / 2)].BinarySearch(first));
        ReadOnlySpan<Entry> entries = MakeEntries(0, 1);
        return Hash(hash, entries.BinarySearch(new Entry { Id = first }, new ByIdDown { Factor = 1 }));
    }

    private static int Arrays(int first, int second)
    {
        int[] values = new int[20];
        for (int i = 0; i < values.Length; i++) values[i] = (i * 7 + first) % 20;
        Array.Reverse(values, second, 4);
        int hash = Hash(Array.IndexOf(values, second), Array.LastIndexOf(values, first));
        Array.Sort(values, second, 5);
        foreach (int value in values) hash = Hash(hash, value);
        Array.Sort(values);
        hash = Hash(hash, Array.BinarySearch(values, second));
        Array.Reverse(values);
        Array.Fill(values, first, second, 3);
        foreach (int value in values) hash = Hash(hash, value);
        Array.Fill(values, second);
        return Hash(hash, values[first]);
    }

    private static int Orders(int first, int second)
    {
        double left = s_doubles[first % s_doubles.Length], right = s_doubles[second % s_doubles.Length];
        int hash = Comparer<double>.Default.Compare(left, right);
        hash = Hash(hash, ((float)left).CompareTo((float)right));
        hash = Hash(hash, (first > 7).CompareTo(second > 7));
        int? some = first > 12 ? null : first, other = second > 12 ? null : second;
        hash = Hash(hash, Comparer<int?>.Default.Compare(some, other));
        hash = Hash(hash, ((nint)first).CompareTo(second));
        hash = Hash(hash, ((long)first - 8).CompareTo(second - 8));
        return Hash(hash, Comparer<Small>.Default.Compare((Small)(first - 8), (Small)(second - 8)));
    }
}
