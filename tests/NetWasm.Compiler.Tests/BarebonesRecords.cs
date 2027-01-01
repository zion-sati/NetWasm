// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;

#pragma warning disable CA1852 // One record's equality depends on whether its class is sealed.

namespace NetWasm.Compiler.Tests.BarebonesPrograms;

internal enum Shade : byte { Dark, Light = 200 }

internal enum Far : long { Near, Away = 1L << 40 }

internal readonly record struct Point(int X, int Y);

internal record struct Mixed(sbyte Tiny, char Letter, long Wide, float Part, double Whole, bool Set, nint Address);

internal record struct Labeled(string? Text, Shade Shade, Far Far, int? Count, (int, string?) Pair, Point Place);

internal record Animal(int Legs, string? Name);

internal record Bird(int Legs, string? Name, int Wings) : Animal(Legs, Name);

internal sealed record Boat(Animal? Owner, Point Place);

internal record Box<T>(T Value);

internal sealed record Rounded(int Value)
{
    public bool Equals(Rounded? other) => other is not null && Value / 10 == other.Value / 10;

    public override int GetHashCode() => Value / 10;
}

// Programs that compare and copy records, whose results are the same in C# on .NET and in barebones C#. Desktop .NET runs this file as
// part of the tests, and BarebonesRecordCompilationTests compiles it as a barebones program.
internal static class BarebonesRecords
{
    public const int Count = 14;

    private static readonly string?[] s_texts = [null, "", "one", "two"];

    // The low 4 bits choose the program, and the next 4 two values.
    public static int Run(int input)
    {
        int left = input >> 4 & 15;
        int right = input >> 8 & 15;
        return (input & 15) switch
        {
            0 => new Point(left & 3, left >> 2) == new Point(right & 3, right >> 2) ? 1 : 0,
            1 => Moved(left, right),
            2 => Mix(left).Equals(Mix(right)) ? 1 : 0,
            3 => Label(left) != Label(right) ? 1 : 0,
            4 => Make(left) == Make(right) ? 1 : 0,
            5 => (Make(left)?.Equals((object?)Make(right)) ?? false) ? 1 : 0,
            6 => new Boat(Make(left), new(left, 1)) == new Boat(Make(right), new(right, 1)) ? 1 : 0,
            7 => new Box<int>(left / 2) == new Box<int>(right / 2) ? 1 : 0,
            8 => new Box<string?>(s_texts[left & 3]) == new Box<string?>(s_texts[right & 3]) ? 1 : 0,
            9 => new Rounded(left) == new Rounded(right) ? 1 : 0,
            10 => new Rounded(left).GetHashCode(),
            11 => Parts(Make(left)),
            12 => EqualityComparer<Shade>.Default.Equals((Shade)(left & 1), (Shade)(right & 1)) ? 1 : 0,
            13 => object.Equals(Make(left), Make(right)) ? 1 : 0,
            _ => -1,
        };
    }

    private static int Moved(int left, int right)
    {
        var point = new Point(left, right);
        var moved = point with { Y = 7 };
        var (x, y) = moved;
        return x * 100 + y * 10 + (moved == point ? 1 : 0);
    }

    // Two that are not a number are equal in a record.
    private static Mixed Mix(int kind) => new((sbyte)(kind & 1), 'a', 1L << 40, (kind & 2) == 0 ? 1.5f : float.NaN, (kind & 4) == 0 ? 2.5 : double.NaN, true, kind >> 3);

    private static Labeled Label(int kind) => new(s_texts[kind & 3], (kind & 4) == 0 ? Shade.Dark : Shade.Light, Far.Away,
        (kind & 8) == 0 ? null : kind & 1, (kind & 1, s_texts[kind >> 2]), new(kind & 2, 1));

    private static Animal? Make(int kind) => (kind & 3) switch
    {
        0 => null,
        1 => new Animal(2, s_texts[kind >> 2]),
        2 => new Bird(2, s_texts[kind >> 2], 2),
        _ => new Bird(2, s_texts[kind >> 2], kind >> 3),
    };

    private static int Parts(Animal? animal) => animal switch
    {
        null => 0,
        Bird { Wings: > 0 } bird => bird.Wings * 10,
        (var legs, "one") => legs,
        { Name: null } => 5,
        _ => 6,
    };
}
