// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Text;

#pragma warning disable CA1305 // The barebones library has no cultures: numbers are text as in the invariant one.

namespace NetWasm.Compiler.Tests.BarebonesPrograms;

// Programs that build text whose length they do not know, whose results are the same in C# on .NET and in barebones C#. Desktop .NET
// runs this file as part of the tests, and BarebonesLibraryCompilationTests compiles it as a barebones program.
internal static class BarebonesBuiltText
{
    public const int Count = 7;

    private static readonly string[] s_words = ["", "a", "text", "Zürich", "多字节", "a longer text than most", "\U0001F600", "x,y"];
    private static readonly double[] s_values = [0, -1.5, 3.25, 1e30, double.NaN, 0.1, -0.0, 123456.789];

    private struct Point
    {
        public int X;
        public double Y;
    }

    // The low 4 bits choose the program, and the next 4 and the 4 after those are its values.
    public static int Run(int input)
    {
        int first = input >> 4 & 15;
        int second = input >> 8 & 15;
        return (input & 15) switch
        {
            0 => Values(first, second),
            1 => Edited(first, second),
            2 => Interpolated(first, second),
            3 => OfBuilders(first, second),
            4 => InAnArena(new Arena(), first, second),
            5 => InTheCallersMemory(first, second),
            6 => Emptied(first, second),
            _ => 0,
        };
    }

    private static int Values(int first, int second)
    {
        var text = new StringBuilder(first * 3);
        for (int index = 0; index <= second * 5; index++)
        {
            text.Append(index * 7919 * (first + 1)).Append(' ').Append(s_words[index & 7]).Append(index % 2 == 0);
            text.Append((byte)index).Append((sbyte)-index).Append((short)(index * -300)).Append((ushort)(index * 300));
            text.Append((uint)index - 2).Append((long)index << 40).Append(ulong.MaxValue - (uint)index);
            text.Append(s_values[index & 7]).Append((float)s_values[index + first & 7]).Append('=', index % 5);
            text.Append(s_words[5], index % 20, 3).Append(s_words[index + first & 7].AsSpan()).AppendLine(s_words[first & 7]).AppendLine();
        }
        int hash = Hash(text);
        text.Clear();
        hash += text.Length + text.Append((string?)null).Length;
        Memory.Delete(text);
        return hash;
    }

    private static int Edited(int first, int second)
    {
        var text = new StringBuilder(s_words[5]);
        text.Insert(first, s_words[second & 7]).Insert(0, 'b').Insert(text.Length, "end".AsSpan());
        text.Remove(second, first & 7);
        text.Replace('t', 'T').Replace('e', 'E', second, 5);
        text[first] = (char)(text[first] + 1);
        int hash = Hash(text);
        text.Length = first + second * 4;
        hash = hash * 31 + Hash(text);
        text.Length = 60;
        hash = hash * 31 + Hash(text);
        Span<char> copied = stackalloc char[24];
        copied.Clear();
        text.CopyTo(second, copied.Slice(first), 5);
        foreach (char value in copied) hash = hash * 31 + value;
        Memory.Delete(text);
        return hash;
    }

    private static int Interpolated(int first, int second)
    {
        var text = new StringBuilder();
        int number = (first - 7) * 1234567;
        double value = s_values[second & 7];
        for (int index = 0; index < 4; index++)
        {
            text.Append($"{number}|{number,14}|{number,-14}|{number:X}|{number,14:X8}|{value}|{value,30}|{(char)('a' + first)}|");
            text.Append($"{s_words[second & 7]}{s_words[first & 7],9}{s_words[first & 7].AsSpan(),-9}{first > second}").AppendLine($"<{index}>");
        }
        int hash = Hash(text);
        Memory.Delete(text);
        return hash;
    }

    private static int OfBuilders(int first, int second)
    {
        var text = new StringBuilder(s_words[first & 7]);
        var other = new StringBuilder(s_words[second & 7]);
        int hash = (text.Equals(other) ? 1 : 0) + (text.Equals(s_words[second & 7].AsSpan()) ? 2 : 0) + (text.Equals(text) ? 4 : 0);
        for (int index = 0; index < 5; index++) text.Append(text).Append(other).Append((StringBuilder?)null);
        text.Append($"[{other}][{other,8}]");
        hash = hash * 31 + Hash(text);
        Memory.Delete(text);
        Memory.Delete(other);
        return hash;
    }

    // Everything handed out stays as it is while the arena grows.
    private static int InAnArena(Arena arena, int first, int second)
    {
        var words = arena.Span<string>(second * 6);
        var points = arena.Span<Point>(second * 6);
        for (int index = 0; index < words.Length; index++)
        {
            int number = index * 7919 * (first - 5);
            words[index] = arena.String($"{index}:{number,-9}{arena.String($"({s_words[index & 7]},{s_words[first & 7]})")}{s_values[index & 7]}");
            points[index].X += arena.Span<byte>(index * first).Length + arena.String(words[index].AsSpan(0, index % 9)).Length;
            points[index].Y += number;
        }
        int hash = 17;
        for (int index = 0; index < words.Length; index++) hash = (hash * 31 + Hash(words[index])) * 31 + points[index].X + (int)points[index].Y;
        foreach (byte value in arena.Span<byte>(second * 700)) hash += value;
        hash = hash * 31 + Hash(arena.String($"")) + Hash(arena.String(default(ReadOnlySpan<char>)));
        arena.Dispose();
        return hash;
    }

    private static int InTheCallersMemory(int first, int second)
    {
        Span<byte> memory = stackalloc byte[first * 40];
        return InAnArena(new Arena(memory), first, second);
    }

    private static int Emptied(int first, int second)
    {
        using var arena = new Arena();
        int hash = 17;
        for (int round = 0; round < 5; round++)
        {
            foreach (int value in arena.Span<int>(second * 90)) hash += value;
            var numbers = arena.Span<int>(first * 50);
            numbers.Fill(round);
            hash = hash * 31 + Hash(arena.String($"{round} {hash} {s_words[second & 7]}"));
            foreach (int value in numbers) hash += value;
            arena.Reset();
        }
        return hash;
    }

    private static int Hash(StringBuilder text)
    {
        int hash = text.Length;
        for (int index = 0; index < text.Length; index++) hash = hash * 31 + text[index];
        return hash;
    }

    private static int Hash(string text)
    {
        int hash = text.Length;
        foreach (char value in text) hash = hash * 31 + value;
        return hash;
    }
}
