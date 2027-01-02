// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Correctness;

// Rectangular arrays of enums that another assembly declares, against desktop .NET: the program's
// metadata names such an enum without saying that it is one. Each member of the array type stacks an element: an
// initializer's Set, Get, Address (an assignment through it, and a ref), and the same in generic code. Beside them stand its
// other types: structs and classes, nested and generic ones, and arrays of arrays with an enum innermost.
public sealed class RectangularArrayEnumCorpusTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void ElementsMatchDesktop() => runner.Run(new(
        "RectangularArrayEnums", "NetWasm.Correctness.RectangularArrayEnums", Source, [.. Enumerable.Range(0, 21)])
    {
        ExposesLegacyTrace = false,
        ReportAllMismatches = true,
    });

    // The size and the sign of each width: a value that a wider or an unsigned load would change, between two others.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void ElementsOfEveryWidthKeepTheirSizeAndSign(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var library = assets.CompileSource("RectangularEnums.Library", Widths);
        ICompilationScenarioExecutor executor = new CompilationScenarioExecutor(assets);

        Assert.Equal(0, executor.Execute(new CompilationScenario(
            "RectangularEnums.Application", WidthsProgram, "RectangularEnums.Application.EntryPoint", true, target, 0, [library])));
    }

    private const string Widths = """
        namespace RectangularEnums.Library;

        public enum I1 : sbyte { Value = -8 }
        public enum U1 : byte { Value = 248 }
        public enum I2 : short { Value = -30000 }
        public enum U2 : ushort { Value = 60000 }
        public enum I4 : int { Value = -2000000000 }
        public enum U4 : uint { Value = 4000000000 }
        public enum I8 : long { Value = -8000000000000000000 }
        public enum U8 : ulong { Value = 16000000000000000000 }
        """;

    private const string WidthsProgram = """
        using RectangularEnums.Library;

        namespace RectangularEnums.Application;

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                var i1 = new I1[1, 3]; i1[0, 1] = I1.Value + (sbyte)input;
                var u1 = new U1[1, 3]; u1[0, 1] = U1.Value + (byte)input;
                var i2 = new I2[1, 3]; i2[0, 1] = I2.Value + (short)input;
                var u2 = new U2[1, 3]; u2[0, 1] = U2.Value + (ushort)input;
                var i4 = new I4[1, 3]; i4[0, 1] = I4.Value + input;
                var u4 = new U4[1, 3]; u4[0, 1] = U4.Value + (uint)input;
                var i8 = new I8[1, 3]; i8[0, 1] = I8.Value + input;
                var u8 = new U8[1, 3]; u8[0, 1] = U8.Value + (ulong)input;

                var failures = (long)i1[0, 1] == -8 && i1[0, 0] == 0 && i1[0, 2] == 0 ? 0 : 1;
                failures |= (long)u1[0, 1] == 248 && u1[0, 0] == 0 && u1[0, 2] == 0 ? 0 : 2;
                failures |= (long)i2[0, 1] == -30000 && i2[0, 0] == 0 && i2[0, 2] == 0 ? 0 : 4;
                failures |= (long)u2[0, 1] == 60000 && u2[0, 0] == 0 && u2[0, 2] == 0 ? 0 : 8;
                failures |= (long)i4[0, 1] == -2000000000 && i4[0, 0] == 0 && i4[0, 2] == 0 ? 0 : 16;
                failures |= (long)u4[0, 1] == 4000000000 && u4[0, 0] == 0 && u4[0, 2] == 0 ? 0 : 32;
                failures |= (long)i8[0, 1] == -8000000000000000000 && i8[0, 0] == 0 && i8[0, 2] == 0 ? 0 : 64;
                failures |= (ulong)u8[0, 1] == 16000000000000000000 && u8[0, 0] == 0 && u8[0, 2] == 0 ? 0 : 128;
                ref var at = ref i1[0, 1];
                at--;
                return failures | ((long)i1[0, 1] == -9 ? 0 : 256);
            }
        }
        """;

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
                    case 19:
                        // The array is one of the enum, though its elements are stacked as integers.
                        object made = new DayOfWeek[1, 1];
                        return (made is DayOfWeek[,] ? 1 : 0) + (made is int[,] ? 2 : 0) + (made.GetType() == typeof(DayOfWeek[,]) ? 4 : 0);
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
