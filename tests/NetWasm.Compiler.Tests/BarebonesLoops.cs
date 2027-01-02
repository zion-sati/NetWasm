// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Runtime.CompilerServices;

namespace NetWasm.Compiler.Tests.BarebonesPrograms;

// Loops that the compiler would version, vectorize or replace by a call in a program with .NET's library, which has the types
// that this takes. Most go through a reference: a ref, in or out parameter, or a struct's this. Each is a method of its own, so
// that it is not inlined where the reference is known. Desktop .NET runs this file as part of the tests, and
// BarebonesLoopCompilationTests compiles it as a barebones program.
internal static unsafe class BarebonesLoops
{
    public const int Count = 28;

    private struct Buffer
    {
        public fixed byte Bytes[320];

        [MethodImpl(MethodImplOptions.NoInlining)]
        public int Sum(int count)
        {
            int sum = 0;
            for (int i = 0; i < count; i++) sum += Bytes[i];
            return sum;
        }
    }

    private struct Total { public int Sum; public int Seen; }

    private const string Text = "The quick brown fox jumps over the lazy dog, and then once more in the other direction.";

    // The low 5 bits choose the loop and the rest is how many elements it takes, at most 79.
    public static int Run(int input)
    {
        Buffer first = default, second = default;
        byte* a = first.Bytes;
        byte* b = second.Bytes;
        int n = (int)((uint)input >> 5) % 80;
        Fill(a);
        switch (input & 31)
        {
            case 0: CopyText(Text, b, n); return Hash(b);
            case 1: Copy(a, b, n); return Hash(b);
            case 2: Set(b, n); return Hash(b);
            case 3: Scale((int*)a, (int*)b, n); return Hash(b);
            case 4: return Sum((int*)a, n);
            case 5: return Most(a, n);
            case 6: return Negatives((int*)a, n);
            case 7: return IndexOf(a, n, 122);
            case 8: return SumBetween(a, a + n);
            case 9: return SumReferences(ref *(int*)a, ref ((int*)a)[n]);
            case 10: Raise((double*)a, (double*)b, n >> 1); return Hash(b);
            case 11: return Letters(Text, n);
            case 12: return Totals(Text, n);
            case 13: return Same(a, b, n);
            case 14: Reverse(a, b, n); return Hash(b);
            case 15: Rows(a, b, n >> 1); return Hash(b);
            case 16: Repeat(in a[1], b, n); return Hash(b);
            case 17: { int sum = 5; AddAll(a, n, ref sum); return sum; }
            case 18: { int seen = 0; Take(a, n, ref seen); return seen; }
            case 19: { Largest(a, n, out int largest); return largest; }
            case 20: return first.Sum(n);
            case 21: { int sum = 0; AddRows(a, n, ref sum); return sum; }
            case 22: { int sum = 0, large = 0; AddAndCount(a, n, ref sum, ref large); return sum * 31 + large; }
            case 23: { Total total = default; AddTo(ref total, a, n); return total.Sum * 31 + total.Seen; }
            case 24: { int hash = 0; HashBackwards(a, n, ref hash); return hash; }
            case 25: { int sum = 0; AddBetween(a, a + n, ref sum); return sum; }
            case 26: { Total total = default; AddRarely(ref total, a, n); return total.Sum * 31 + total.Seen; }
            case 27: { int value = 3; return Read(ref value, n); }
            default: return 0;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Fill(byte* to) { for (int i = 0; i < 320; i++) to[i] = (byte)(i * 37 + 11); }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void CopyText(string from, byte* to, int count) { for (int i = 0; i < count; i++) to[i] = (byte)from[i]; }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Copy(byte* from, byte* to, int count) { for (int i = 0; i < count; i++) to[i] = from[i]; }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Set(byte* to, int count) { for (int i = 0; i < count; i++) to[i] = 7; }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Scale(int* from, int* to, int count) { for (int i = 0; i < count; i++) to[i] = from[i] * 3 + 1; }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int Sum(int* from, int count)
    {
        int sum = 0;
        for (int i = 0; i < count; i++) sum += from[i];
        return sum;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int Most(byte* from, int count)
    {
        int most = 0;
        for (int i = 0; i < count; i++) if (from[i] > most) most = from[i];
        return most;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int Negatives(int* from, int count)
    {
        int seen = 0;
        for (int i = 0; i < count; i++) if (from[i] < 0) seen++;
        return seen;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int IndexOf(byte* from, int count, byte value)
    {
        for (int i = 0; i < count; i++) if (from[i] == value) return i;
        return -1;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int SumBetween(byte* from, byte* to)
    {
        int sum = 0;
        while (from != to) sum += *from++;
        return sum;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int SumReferences(ref int from, ref int to)
    {
        int sum = 0;
        fixed (int* start = &from, end = &to)
        {
            for (int* at = start; at < end; at++) sum ^= *at;
        }
        return sum;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Raise(double* from, double* to, int count) { for (int i = 0; i < count; i++) to[i] = from[i] + 1.5; }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int Letters(string text, int most)
    {
        int length = 0;
        for (int i = 0; i < text.Length; i++) if (length < most && text[i] != ' ') length++;
        return length;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int Totals(string text, int count)
    {
        Total total = default;
        for (int i = 0; i < count; i++) Add(ref total, text[i]);
        return total.Sum * 31 + total.Seen;
    }

    private static void Add(ref Total total, char character)
    {
        if (character == ' ') return;
        total.Sum += character;
        total.Seen++;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int Same(byte* left, byte* right, int count)
    {
        int same = 0;
        while (same < count && left[same] == right[same]) same++;
        return same;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Reverse(byte* from, byte* to, int count) { for (int i = count - 1; i >= 0; i--) to[i] = from[count - 1 - i]; }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Rows(byte* from, byte* to, int width)
    {
        for (int y = 0; y < 8; y++) for (int x = 0; x < width; x++) to[y * 40 + x] = (byte)(from[x] ^ y);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Repeat(in byte value, byte* to, int count) { for (int i = 0; i < count; i++) to[i] = value; }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void AddAll(byte* from, int count, ref int sum) { for (int i = 0; i < count; i++) sum += from[i]; }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Take(byte* from, int count, ref int seen)
    {
        while (seen < count)
        {
            int taken = Part(from + seen);
            seen += taken;
            if ((taken & 15) == 15) break;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int Part(byte* from) => (*from & 7) + 1;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Largest(byte* from, int count, out int largest)
    {
        largest = 0;
        for (int i = 0; i < count; i++) if (from[i] > largest) largest = from[i];
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void AddRows(byte* from, int width, ref int sum)
    {
        for (int y = 0; y < 4; y++) for (int x = 0; x < width; x++) sum += from[y * 40 + x];
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void AddAndCount(byte* from, int count, ref int sum, ref int large)
    {
        for (int i = 0; i < count; i++)
        {
            sum += from[i];
            if (from[i] > 99) large++;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void AddTo(ref Total total, byte* from, int count)
    {
        for (int i = 0; i < count; i++)
        {
            total.Sum += from[i];
            if (from[i] > 99) total.Seen++;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void HashBackwards(byte* from, int count, ref int hash)
    {
        for (int i = count - 1; i >= 0; i--) hash = hash * 31 + from[i];
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void AddBetween(byte* from, byte* to, ref int sum) { while (from < to) sum += *from++; }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void AddRarely(ref Total total, byte* from, int count)
    {
        for (int i = 0; i < count; i++)
        {
            if (from[i] == 48) Reset(ref total);
            else total.Sum += from[i];
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Reset(ref Total total) { total.Sum ^= 0x55; total.Seen++; }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int Read(ref int value, int count)
    {
        int sum = 0;
        for (int i = 0; i < count; i++) sum += value ^ i;
        return sum;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int Hash(byte* bytes)
    {
        int hash = 17;
        for (int i = 0; i < 320; i++) hash = hash * 31 + bytes[i];
        return hash;
    }
}
