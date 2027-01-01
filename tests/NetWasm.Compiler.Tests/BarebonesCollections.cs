// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace NetWasm.Compiler.Tests.BarebonesPrograms;

// Programs that keep values in collections, whose results are the same in C# on .NET and in barebones C#. Desktop .NET runs this file
// as part of the tests, and BarebonesLibraryCompilationTests compiles it as a barebones program, where each deletes what it made.
internal static class BarebonesCollections
{
    public const int Count = 13;

    private static readonly int[] s_lengths = [0, 1, 2, 3, 4, 5, 8, 9, 15, 16, 17, 33, 64, 100, 129, 1000];
    private static readonly string[] s_words = ["delta", "alpha", "", "echo", "bravo", "alpha", "charlie"];

    private struct Entry : IComparable<Entry>, IEquatable<Entry>
    {
        public long Key;
        public int Id;
        public byte Tag;
        public readonly int CompareTo(Entry other) => Key != other.Key ? Key.CompareTo(other.Key) : Id.CompareTo(other.Id);
        public readonly bool Equals(Entry other) => Key == other.Key && Id == other.Id;
        public override readonly bool Equals(object? obj) => false;
        public override readonly int GetHashCode() => Id;
    }

    private sealed class ByIdDown : IComparer<Entry>
    {
        public int Compare(Entry x, Entry y) => y.Id.CompareTo(x.Id);
    }

    // The low 4 bits choose the program, and the next 4 and the 4 after those are its values.
    public static int Run(int input)
    {
        int first = input >> 4 & 15;
        int second = input >> 8 & 15;
        int length = s_lengths[second];
        return (input & 15) switch
        {
            0 => Grown(first, length),
            1 => Edited(first, length),
            2 => OfItself(first, length),
            3 => Searched(first, second),
            4 => Sorted(first, length),
            5 => Sized(first, length),
            6 => Counted(first, length),
            7 => ByText(first, second),
            8 => ByRecord(first, length),
            9 => InSets(first, length),
            10 => InTurn(first, length),
            11 => OnTop(first, length),
            12 => HashCodes(first, second),
            _ => 0,
        };
    }

    private static int Grown(int first, int length)
    {
        var list = new List<int>();
        int hash = list.Capacity;
        for (int index = 0; index < length; index++)
        {
            list.Add(index * first);
            hash = hash * 31 + list.Capacity;
        }
        foreach (int value in list) hash = hash * 31 + value;
        for (int index = 0; index < list.Count; index += 3) list[index] ^= first;
        if (length > 0) hash += list[^1] * 7 + list[0];
        hash = Hash(hash, CollectionsMarshal.AsSpan(list));
        Memory.Delete(list);
        return hash;
    }

    private static int Edited(int first, int length)
    {
        var list = new List<Entry>(first);
        for (int index = 0; index < length; index++)
        {
            var entry = new Entry { Key = index % 7, Id = index, Tag = (byte)first };
            if (index % 3 == 0) list.Insert(index * first % (list.Count + 1), entry); else list.Add(entry);
            if (index % 5 == 4) list.RemoveAt(index * 11 % list.Count);
        }
        int hash = list.Remove(new Entry { Key = first % 7, Id = first }) ? 1 : 0;
        if (list.Count > 4) list.RemoveRange(first % 3, list.Count / 4);
        list.RemoveRange(list.Count, 0);
        foreach (Entry entry in list) hash = hash * 31 + (int)entry.Key * 7 + entry.Id + entry.Tag;
        list.Clear();
        hash = hash * 31 + list.Count + list.Capacity;
        Memory.Delete(list);
        return hash;
    }

    // Spans of the list's own memory, which adding them may replace.
    private static int OfItself(int first, int length)
    {
        List<int> list = [1, 2, 3, .. s_lengths.AsSpan(first)];
        list.AddRange(s_lengths);
        list.AddRange(CollectionsMarshal.AsSpan(list));
        list.InsertRange(first, CollectionsMarshal.AsSpan(list).Slice(first, 3));
        list.EnsureCapacity(list.Count + 5);
        list.InsertRange(first, CollectionsMarshal.AsSpan(list).Slice(first, 5));
        list.AddRange(length, first);
        list.AddRange();
        int hash = Hash(list.Capacity, CollectionsMarshal.AsSpan(list));
        Memory.Delete(list);
        return hash;
    }

    private static int Searched(int first, int second)
    {
        var words = new List<string> { "alpha", s_words[first % 7], "bravo", s_words[second % 7], "alpha" };
        string word = s_words[(first + second) % 7];
        int hash = words.IndexOf(word) + 10 * words.LastIndexOf(word) + (words.Contains(word) ? 100 : 0);
        hash = hash * 31 + words.IndexOf(word, second % 6) + words.IndexOf("alpha", first % 3, 2);
        var numbers = new List<int>();
        for (int index = 0; index <= second; index++) numbers.Add(index * 3);
        hash = hash * 31 + numbers.BinarySearch(first * 2);
        hash = hash * 31 + numbers.BinarySearch(first, null);
        Span<int> copy = stackalloc int[20];
        numbers.CopyTo(copy);
        hash = Hash(hash, copy);
        Memory.Delete(numbers);
        Memory.Delete(words);
        return hash;
    }

    private static int Sorted(int first, int length)
    {
        var list = new List<Entry>();
        for (int index = 0; index < length; index++) list.Add(new Entry { Key = index * 7919 % (first + 2), Id = index });
        list.Sort();
        int hash = Hash(0, list);
        var order = new ByIdDown();
        list.Sort(order);
        hash = Hash(hash, list) + list.BinarySearch(new Entry { Id = first }, order);
        list.Reverse();
        list.Reverse(length / 3, length / 2);
        hash = Hash(hash, list);
        list.Sort((IComparer<Entry>?)null);
        hash = Hash(hash, list) + list.BinarySearch(new Entry { Key = 1, Id = 1 });
        Memory.Delete(order);
        Memory.Delete(list);
        return hash;
    }

    private static int Sized(int first, int length)
    {
        var list = new List<long>(length);
        int hash = list.EnsureCapacity(first);
        for (int index = 0; index < length; index++) list.Add(index);
        list.TrimExcess();
        hash = hash * 31 + list.Capacity;
        list.Capacity += first;
        hash = hash * 31 + list.EnsureCapacity(length + 1);
        CollectionsMarshal.SetCount(list, length / 2);
        list.TrimExcess();
        hash = hash * 31 + list.Capacity + list.Count;
        CollectionsMarshal.SetCount(list, length + first);
        hash = hash * 31 + list.Capacity + list.Count;
        for (int index = 0; index < length / 2; index++) hash += (int)list[index];
        long[] array = new long[list.Count + 2];
        CollectionsMarshal.AsSpan(list).Fill(first);
        list.CopyTo(array);
        list.CopyTo(array, 2);
        if (length > 0) list.CopyTo(0, array, 1, 1);
        foreach (long value in array) hash = hash * 31 + (int)value;
        Memory.Delete(array);
        list.Clear();
        list.Capacity = 0;
        hash = hash * 31 + list.Capacity;
        Memory.Delete(list);
        return hash;
    }

    private static int Counted(int first, int length)
    {
        var counts = new Dictionary<int, long>();
        for (int index = 0; index < length; index++)
        {
            int key = index * 7919 % (first * 9 + 1) - 5;
            counts[key] = counts.TryGetValue(key, out long count) ? count + index : 1;
            if (index % 4 == 3) counts.Remove(index % 11, out count);
        }
        int hash = counts.Count;
        foreach (KeyValuePair<int, long> pair in counts) hash = hash * 31 + pair.Key * 7 + (int)pair.Value;
        foreach (int key in counts.Keys) if (key % 3 == 0) counts.Remove(key);
        hash = hash * 31 + counts.EnsureCapacity(0) * 0 + (counts.TryAdd(first, 5) ? 1 : 0) + (counts.TryAdd(first, 6) ? 1 : 0);
        CollectionsMarshal.GetValueRefOrAddDefault(counts, -1000, out bool exists) += 3;
        foreach (long value in counts.Values) hash = hash * 31 + (int)value;
        hash = hash * 31 + (exists ? 1 : 0) + (counts.ContainsValue(5) ? 2 : 0) + (int)counts.GetValueOrDefault(first) + (int)counts.GetValueOrDefault(-7, -8);
        int[] keys = new int[counts.Count + 1];
        counts.Keys.CopyTo(keys, 1);
        hash = Hash(hash, keys);
        counts.TrimExcess();
        foreach (int key in counts.Keys) hash += (int)counts[key];
        counts.Clear();
        hash = hash * 31 + counts.Count + (counts.ContainsKey(first) ? 1 : 0);
        counts.Add(3, 4);
        foreach ((int key, long value) in counts) hash = hash * 31 + key + (int)value;
        Memory.Delete(keys);
        Memory.Delete(counts);
        return hash;
    }

    private sealed class ByLength : IEqualityComparer<string>
    {
        public bool Equals(string? x, string? y) => x?.Length == y?.Length;
        public int GetHashCode(string obj) => obj.Length;
    }

    private static int ByText(int first, int second)
    {
        var numbers = new Dictionary<string, int>(first) { { "alpha", 1 }, { "bravo", 2 }, { "echo", 3 } };
        numbers[s_words[first % 7]] = 10;
        ref int found = ref CollectionsMarshal.GetValueRefOrNullRef(numbers, s_words[second % 7]);
        if (!System.Runtime.CompilerServices.Unsafe.IsNullRef(ref found)) found += 100;
        string made = new string(s_words[second % 7].AsSpan());
        int hash = numbers.GetValueOrDefault(made, -1);
        foreach (KeyValuePair<string, int> pair in numbers) hash = hash * 31 + pair.Key.Length * 1000 + pair.Value;
        Memory.Delete(made);
        Memory.Delete(numbers);
        var comparer = new ByLength();
        var lengths = new Dictionary<string, int>(comparer);
        for (int index = 0; index <= first; index++) lengths[s_words[index % 7]] = index;
        foreach (string word in lengths.Keys) hash = hash * 31 + word.Length * 7 + lengths[word];
        hash += lengths.ContainsKey(s_words[second % 7]) ? 1 : 0;
        Memory.Delete(lengths);
        Memory.Delete(comparer);
        return hash;
    }

    private enum Side : short { Left = -1, Right = 1 }

    private readonly record struct Point(int X, long Y);

    private sealed record Place(string Name, Point At, Side Side, int? Floor, (byte, double) Rest);

    private static int ByRecord(int first, int length)
    {
        var points = new Dictionary<Point, int>();
        for (int index = 0; index < length; index++) points[new Point(index % (first + 1), index % 3 - 1)] = index;
        int hash = points.Count;
        foreach (KeyValuePair<Point, int> pair in points) hash = hash * 31 + pair.Key.X + (int)pair.Key.Y * 5 + pair.Value;
        Memory.Delete(points);
        var places = new HashSet<Place>();
        var made = new List<Place>();
        for (int index = 0; index < length % 100; index++)
        {
            var place = new Place(s_words[index % 7], new Point(index % 2, 5), index % 3 == 0 ? Side.Left : Side.Right,
                index % 4 == 0 ? null : index % 4, ((byte)(index % 2), first - 1.5));
            made.Add(place);
            hash = hash * 31 + (places.Add(place) ? 1 : 0);
        }
        hash = hash * 31 + places.Count;
        Memory.Delete(places);
        foreach (Place place in made) Memory.Delete(place);
        Memory.Delete(made);
        return hash;
    }

    private static int InSets(int first, int length)
    {
        var set = new HashSet<double>(first) { 0.0, -0.0, double.NaN, -double.NaN };
        for (int index = 0; index < length; index++)
        {
            set.Add(index * 0.5 % (first + 1));
            if (index % 3 == 2) set.Remove(index * 0.25);
        }
        int hash = set.Count + (set.TryGetValue(-0.0, out double zero) && !double.IsNegative(zero) ? 100 : 0);
        foreach (double value in set)
        {
            hash = hash * 31 + (int)(value * 4);
            if (value > first / 2) set.Remove(value);
        }
        set.EnsureCapacity(100);
        set.TrimExcess();
        double[] array = new double[set.Count + 1];
        set.CopyTo(array);
        set.CopyTo(array, 1);
        foreach (double value in array) hash = hash * 31 + (int)(value * 4);
        Memory.Delete(array);
        set.Clear();
        hash = hash * 31 + set.Count + (set.Contains(1) ? 1 : 0);
        Memory.Delete(set);
        var words = new HashSet<string?> { null, "alpha", "alpha", null };
        hash = hash * 31 + words.Count + (words.Contains(null) ? 1 : 0) + (words.Contains(s_words[first % 7]) ? 2 : 0);
        Memory.Delete(words);
        return hash;
    }

    private static int InTurn(int first, int length)
    {
        var queue = new Queue<int>(first);
        int hash = 0;
        for (int index = 0; index < length; index++)
        {
            queue.Enqueue(index);
            if (index % 3 != 0) hash = hash * 31 + queue.Dequeue() + queue.Capacity;
            if (index % 40 == 39) queue.TrimExcess();
        }
        foreach (int value in queue) hash = hash * 31 + value;
        int[] array = new int[queue.Count + 1];
        queue.CopyTo(array, 1);
        hash = Hash(hash, array) + (queue.Contains(length - 1) ? 1 : 0) + (queue.Contains(-1) ? 2 : 0) + queue.EnsureCapacity(length);
        Memory.Delete(array);
        hash = hash * 31 + (queue.TryPeek(out int next) ? next : -1);
        while (queue.TryDequeue(out next)) hash = hash * 31 + next;
        queue.Enqueue(first);
        hash = hash * 31 + queue.Peek() + queue.Count;
        queue.Clear();
        hash = hash * 31 + queue.Count;
        Memory.Delete(queue);
        return hash;
    }

    private static int OnTop(int first, int length)
    {
        var stack = new Stack<long>(first);
        int hash = 0;
        for (int index = 0; index < length; index++)
        {
            stack.Push(index);
            if (index % 4 == 3) hash = hash * 31 + (int)stack.Pop() + (int)stack.Peek() + stack.Capacity;
        }
        foreach (long value in stack) hash = hash * 31 + (int)value;
        long[] array = new long[stack.Count + 1];
        stack.CopyTo(array, 1);
        foreach (long value in array) hash = hash * 31 + (int)value;
        Memory.Delete(array);
        stack.TrimExcess();
        hash = hash * 31 + stack.Capacity + stack.EnsureCapacity(length + 1) + (stack.Contains(first) ? 1 : 0);
        hash = hash * 31 + (stack.TryPeek(out long top) ? (int)top : -1);
        while (stack.TryPop(out top)) hash = hash * 31 + (int)top;
        stack.Clear();
        Memory.Delete(stack);
        return hash;
    }

    private enum Wide : ulong { Most = ulong.MaxValue - 5 }
    private enum Small : sbyte { Least = -128 }
    private enum Bytes : byte { Most = 255 }

    // Those that are the same in each run of .NET.
    private static int HashCodes(int first, int second)
    {
        long value = (long)(first - 7) << second * 4 ^ second;
        int hash = value.GetHashCode() * 31 + ((ulong)value).GetHashCode() + ((int)value).GetHashCode() + ((uint)value).GetHashCode();
        hash = hash * 31 + ((short)value).GetHashCode() + ((ushort)value).GetHashCode() + ((sbyte)value).GetHashCode() + ((byte)value).GetHashCode();
        hash = hash * 31 + ((char)value).GetHashCode() + (first > second).GetHashCode();
        double real = BitConverter.Int64BitsToDouble(value << 40);
        hash = hash * 31 + real.GetHashCode() + ((float)real).GetHashCode() + (value * 0.5).GetHashCode() + (value * 0.5f).GetHashCode();
        hash = hash * 31 + (0.0).GetHashCode() + (-0.0).GetHashCode() + double.NaN.GetHashCode() + (-0f).GetHashCode();
        hash = hash * 31 + new Point(first, value).GetHashCode();
        hash = hash * 31 + EqualityComparer<Side>.Default.GetHashCode((Side)value) + EqualityComparer<Wide>.Default.GetHashCode(Wide.Most - (ulong)first);
        hash = hash * 31 + EqualityComparer<Small>.Default.GetHashCode((Small)value) + EqualityComparer<Bytes>.Default.GetHashCode((Bytes)value);
        int? maybe = first == 0 ? null : first;
        hash = hash * 31 + EqualityComparer<int?>.Default.GetHashCode(maybe!) + EqualityComparer<string?>.Default.GetHashCode(null!);
        string word = s_words[first % 7];
        bool same = HashCode.Combine(first, word, value, Side.Left) == HashCode.Combine(first, s_words[second % 7], value, Side.Left);
        var code = new HashCode();
        code.Add(word);
        code.Add(second);
        same ^= code.ToHashCode() == HashCode.Combine(word, second);
        return hash * 2 + (same ? 1 : 0);
    }

    private static int Hash(int hash, ReadOnlySpan<int> values)
    {
        foreach (int value in values) hash = hash * 31 + value;
        return hash;
    }

    private static int Hash(int hash, List<Entry> list)
    {
        foreach (Entry entry in list) hash = hash * 31 + (int)entry.Key * 7 + entry.Id;
        return hash;
    }
}
