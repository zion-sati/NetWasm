// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness;

// Rectangular arrays of enums that another assembly declares, over each width, against desktop .NET: the program's
// metadata names such an enum without saying that it is one. Each member of the array type stacks an element: an
// initializer's Set, Get, Address (an assignment through it, and a ref), and the same in generic code. Beside them stand its
// other types: structs and classes, nested and generic ones, and arrays of arrays with an enum innermost.
public sealed class RectangularArrayEnumCorpusTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void ElementsMatchDesktop() => runner.Run(new(
        "RectangularArrayEnums", "NetWasm.Correctness.RectangularArrayEnums", Source, [.. Enumerable.Range(0, 20)])
    {
        ExposesLegacyTrace = false,
        ReportAllMismatches = true,
    });

    private const string Source = """
        using System;
        using System.Collections.Generic;
        using System.Globalization;
        using System.IO;
        using System.Security;

        namespace NetWasm.Correctness.RectangularArrayEnums;

        public sealed class Holder
        {
            public DayOfWeek[,] Days = { { DayOfWeek.Friday, DayOfWeek.Monday } };
        }

        public static class EntryPoint
        {
            private static T Last<T>(T[,] grid) => grid[grid.GetLength(0) - 1, grid.GetLength(1) - 1];

            private static void Fill<T>(T[,,] cube, T value) => cube[0, 1, 0] = value;

            private static ref T At<T>(T[,] grid, int row, int column) => ref grid[row, column];

            private static int Number(DayOfWeek day) => (int)day;

            public static int Run(int input)
            {
                var holder = new Holder();
                switch (input)
                {
                    case 0:
                        return Number(holder.Days[0, 0]) * 10 + Number(holder.Days[0, 1]);
                    case 1:
                        holder.Days[0, 1]++;
                        return holder.Days[0, 1] == DayOfWeek.Tuesday ? 1 : 0;
                    case 2:
                        ref var first = ref holder.Days[0, 0];
                        first -= 2;
                        return (int)Last(new[,] { { holder.Days[0, 0] } });
                    case 3:
                        var cube = new DateTimeKind[1, 2, 1];
                        Fill(cube, DateTimeKind.Local);
                        return (int)cube[0, 1, 0] * 10 + (int)cube[0, 0, 0];
                    case 4:
                        var access = new FileAccess[2, 2];
                        access[1, 1] |= FileAccess.Read;
                        access[1, 1] |= FileAccess.Write;
                        return (int)access[1, 1] * 10 + (int)access[1, 0];
                    case 5:
                        // Over a byte.
                        var rules = new SecurityRuleSet[1, 2] { { SecurityRuleSet.Level1, SecurityRuleSet.Level2 } };
                        At(rules, 0, 0) = (SecurityRuleSet)250;
                        return (int)rules[0, 0] * 10 + (int)rules[0, 1];
                    case 6:
                        var maybe = new DayOfWeek?[1, 2];
                        maybe[0, 1] = DayOfWeek.Saturday;
                        return (maybe[0, 0] is null ? 10 : 0) + (int)maybe[0, 1]!.Value;
                    case 7:
                        var sum = 0;
                        foreach (var day in holder.Days) sum = sum * 10 + (int)day;
                        return sum;
                    case 8:
                        var bounded = (DayOfWeek[,])Array.CreateInstance(typeof(DayOfWeek), new[] { 1, 1 }, new[] { 2, 3 });
                        bounded[2, 3] = DayOfWeek.Thursday;
                        return (int)bounded[2, 3];
                    case 9:
                        return (int)Last(new CalendarWeekRule[1, 1] { { CalendarWeekRule.FirstFullWeek } });
                    case 10:
                        // Nested in a class.
                        var folders = new Environment.SpecialFolder[1, 2] { { Environment.SpecialFolder.Personal, Environment.SpecialFolder.Desktop } };
                        folders[0, 1] = folders[0, 0];
                        return (int)At(folders, 0, 1);
                    case 11:
                        var times = new TimeSpan[,] { { new(1), new(2) } };
                        times[0, 0] += times[0, 1];
                        return (int)At(times, 0, 0).Ticks;
                    case 12:
                        var pairs = new KeyValuePair<DayOfWeek, long>[1, 1];
                        pairs[0, 0] = new(DayOfWeek.Friday, 7);
                        return (int)pairs[0, 0].Key * 10 + (int)At(pairs, 0, 0).Value;
                    case 13:
                        // Nested in a generic class.
                        var walks = new List<DayOfWeek>.Enumerator[1, 2];
                        walks[0, 1] = new List<DayOfWeek> { DayOfWeek.Tuesday, DayOfWeek.Friday }.GetEnumerator();
                        walks[0, 1].MoveNext();
                        walks[0, 1].MoveNext();
                        return (int)walks[0, 1].Current;
                    case 14:
                        var versions = new Version[,] { { new(1, 2), null! } };
                        versions[0, 1] = versions[0, 0];
                        return At(versions, 0, 1).Minor;
                    case 15:
                        var lists = new List<DayOfWeek>[1, 1];
                        lists[0, 0] = new() { DayOfWeek.Saturday };
                        return (int)Last(lists)[0];
                    case 16:
                        // A vector of grids.
                        var grids = new DayOfWeek[][,] { new[,] { { DayOfWeek.Monday } }, holder.Days };
                        grids[0][0, 0]++;
                        return (int)grids[0][0, 0] * 10 + (int)grids[1][0, 0];
                    case 17:
                        // A grid of vectors.
                        var rows = new DayOfWeek[1, 2][];
                        rows[0, 1] = new[] { DayOfWeek.Monday, DayOfWeek.Wednesday };
                        rows[0, 1][0] = rows[0, 1][1];
                        return (int)At(rows, 0, 1)[0];
                    case 18:
                        // A grid of grids.
                        var nested = new DayOfWeek[1, 1][,];
                        nested[0, 0] = holder.Days;
                        nested[0, 0][0, 1] = DayOfWeek.Saturday;
                        return (int)holder.Days[0, 1];
                    default:
                        object[,] covariant = new string[1, 1];
                        try
                        {
                            covariant[0, 0] = DayOfWeek.Monday;
                            return 0;
                        }
                        catch (ArrayTypeMismatchException)
                        {
                            return 1;
                        }
                }
            }

            public static int Trace() => 0;
        }
        """;
}
