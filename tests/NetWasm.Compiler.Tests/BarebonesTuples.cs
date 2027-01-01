// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.BarebonesPrograms;

// Programs with tuples, whose results are the same in C# on .NET and in barebones C#. Desktop .NET runs this file as part of the
// tests, and BarebonesTupleCompilationTests compiles it as a barebones program.
internal static class BarebonesTuples
{
    public const int Count = 13;

    private static readonly (int, long)[] s_rows = new (int, long)[4];
    private static (int Low, int High) s_range;

    private struct Point
    {
        public int X, Y;

        public readonly void Deconstruct(out int x, out int y)
        {
            x = X;
            y = Y;
        }
    }

    // The low 4 bits choose the program and the rest is what it is given.
    public static int Run(int input)
    {
        int value = input >> 4;
        return (input & 15) switch
        {
            0 => Swap(value, value * 3),
            1 => Divide(value, 7).Quotient * 100 + Divide(value, 7).Remainder,
            2 => Deconstructed(value),
            3 => Same((value, 'x'), (4, 'x')) + Same((value, 'x'), (4, 'y')),
            4 => Nested(value),
            5 => Ten(value),
            6 => Paired(value, "text").Second == null ? 1 : Paired(value, "text").First,
            7 => Changed(value),
            8 => Stored(value),
            9 => Rotated(value),
            10 => Moved(new Point { X = value, Y = value + 1 }),
            11 => Mixed(value),
            12 => Maybe(value) is (int number, true) ? number : -1,
            _ => -2,
        };
    }

    private static int Swap(int left, int right)
    {
        (left, right) = (right, left);
        return left * 1000 + right;
    }

    private static (int Quotient, int Remainder) Divide(int value, int by) => (value / by, value % by);

    private static int Deconstructed(int value)
    {
        var (quotient, _) = Divide(value, 3);
        int remainder;
        (_, remainder) = Divide(value, 3);
        return quotient * 10 + remainder;
    }

    private static int Same((int, char) left, (int Number, char Letter) right) => (left == right ? 1 : 0) + (left != right ? 10 : 0);

    private static int Nested(int value)
    {
        (int, (long, byte)) nested = (value, (value * 2L, (byte)value));
        return (int)(nested.Item2.Item1 + nested.Item2.Item2) + (nested == (4, (8, 4)) ? 1000 : 0);
    }

    // C# keeps the elements after the seventh in a tuple of their own.
    private static int Ten(int value)
    {
        var ten = (value, 2, 3, 4, 5, 6, 7, value + 8, 9L, (short)10);
        ten.Item9 += ten.Item1;
        return (int)(ten.Item8 * 100 + ten.Item9 * 10 + ten.Item10) + (ten == (4, 2, 3, 4, 5, 6, 7, 12, 13, 10) ? 5000 : 0);
    }

    private static (TFirst First, TSecond Second) Paired<TFirst, TSecond>(TFirst first, TSecond second) => (first, second);

    private static int Changed(int value)
    {
        (int A, double B) pair = default;
        pair.A += value;
        pair.B = pair.A / 2.0;
        var copy = pair;
        copy.A = -1;
        return pair.A * 10 + (int)(pair.B * 4) + copy.A;
    }

    private static int Stored(int value)
    {
        s_rows[value & 3] = (value, long.MaxValue - value);
        s_rows[(value + 1) & 3].Item1 = 5;
        s_range = (value, value + 9);
        s_range.Low--;
        int total = s_range.High - s_range.Low;
        foreach (var (number, large) in s_rows) total = total * 3 + number + (int)(large >> 40);
        s_rows[value & 3] = default;
        s_rows[(value + 1) & 3] = default;
        return total;
    }

    private static int Rotated(int count)
    {
        var (a, b, c) = (1, 2, 3);
        for (int i = 0; i < count; i++) (a, b, c) = (b, c, a);
        return a * 100 + b * 10 + c;
    }

    private static int Moved(Point point)
    {
        var (x, y) = point;
        (point.Y, point.X) = point;
        return x * 1000 + y * 100 + point.X * 10 + point.Y;
    }

    private static int Mixed(int value) => (value, -value) switch
    {
        (0, _) => 1,
        ( > 3, < -5) => 2,
        (_, -4) => 3,
        var (left, right) => left - right,
    };

    private static (int, bool)? Maybe(int value) => value > 3 ? (value, value != 6) : null;
}
