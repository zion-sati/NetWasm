// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Arguments and locals as an exception filter and the code after its handler see them: .NET 11.0.1's ExceptionTests
// cases (ExceptionFilter_PreservesArgumentsAndLocals and ExceptionFilter_PreservesArgumentChanges), each with the
// arguments upstream passes and with arguments the program cannot know before it runs. Every scenario returns 1 when
// it sees what upstream expects, as desktop .NET does, at every preset.
public sealed class ExceptionFilterLocalsCompilationTests(CorrectnessTestRunner runner)
{
    public static TheoryData<FinalWasmOptimization> Levels =>
    [
        FinalWasmOptimization.None, FinalWasmOptimization.O0, FinalWasmOptimization.O1,
        FinalWasmOptimization.O3, FinalWasmOptimization.Oz,
    ];

    [Theory]
    [MemberData(nameof(Levels))]
    public void FiltersAndTheCodeAfterThemSeeArgumentsAndLocalsAsDesktopDoes(FinalWasmOptimization optimization) =>
        runner.Run(new("ExceptionFilterLocals" + optimization, "ExceptionFilterLocals", Source,
            [.. Enumerable.Range(0, 20)])
        {
            ExpectedReturnValue = 1,
            ReportAllMismatches = true,
            Optimization = optimization,
            ExecuteOptimizedWasm = optimization is not (FinalWasmOptimization.None or FinalWasmOptimization.O0),
        });

    private const string Source = """
        using System;
        using System.Collections.Generic;
        using System.IO;
        using System.Runtime.CompilerServices;
        namespace ExceptionFilterLocals;

        public static class EntryPoint
        {
            public static int Trace() => 0;

            // Inputs 0-9 pass upstream's arguments; inputs 10-19 run the same scenarios on arguments made from the input.
            public static int Run(int input)
            {
                var computed = input >= 10;
                var name = computed ? "n" + input : "name";
                var number = computed ? input * 3 : 42;
                var seven = computed ? input - 8 : 7;
                var x = computed ? "x".Substring(0, 1 + input / 100) : "x";
                return (input % 10) switch
                {
                    0 => Check(ArgumentAfterFilteredCatch(name), name + ": InvalidDataException"),
                    1 => Check(ArgumentAfterPlainCatch(name), name + ": InvalidDataException"),
                    2 => Check(new ExceptionFilterProbe { Flag = true }.LocalsSetInFilteredCatch(), "0 0 True"),
                    3 => LocalBeforeFilteredCatch(seven) == seven * 4 ? 1 : 2,
                    4 => IntegerArgumentAfterFilteredCatch(number) == number ? 1 : 2,
                    5 => ArgumentInFilter(x) ? 1 : 2,
                    6 => Check(ArgumentInsideFilteredCatch(name), name + ": InvalidDataException"),
                    7 => Check(ArgumentInOuterFilteredCatch(name), name + " x"),
                    8 => Check(ChangedArgumentsInFilter(number, name, false), (number + 7) + ": " + name + "-filter"),
                    _ => Check(ChangedArgumentsInFilter(number, name, true), (number + 7) + ": " + name + "-filter"),
                };
            }

            // 1 for the expected text; otherwise a value made from the text seen, the same in every process.
            private static int Check(string actual, string expected)
            {
                if (actual == expected) return 1;
                var hash = 17;
                foreach (var character in actual) hash = hash * 31 + character;
                return hash == 1 ? 3 : hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void ThrowForFilter() => throw new InvalidDataException("x");

            // Upstream reads e.GetType().Name. A NetWasm program reads type names from a sidecar the harness does not
            // provide, so the port names the exception by type test.
            private static string NameOf(Exception e) => e switch
            {
                InvalidDataException => nameof(InvalidDataException),
                NotSupportedException => nameof(NotSupportedException),
                _ => "other",
            };

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ArgumentAfterFilteredCatch(string name)
            {
                string result;
                try
                {
                    ThrowForFilter();
                    result = "ok";
                }
                catch (Exception e) when (e is InvalidDataException or NotSupportedException)
                {
                    result = NameOf(e);
                }
                return name + ": " + result;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ArgumentAfterPlainCatch(string name)
            {
                string result;
                try
                {
                    ThrowForFilter();
                    result = "ok";
                }
                catch (Exception e)
                {
                    if (e is not InvalidDataException)
                        throw;
                    result = NameOf(e);
                }
                return name + ": " + result;
            }

            private sealed class ExceptionFilterProbe
            {
                public bool Flag { get; set; }

                [MethodImpl(MethodImplOptions.NoInlining)]
                public string LocalsSetInFilteredCatch()
                {
                    List<int> a;
                    List<int> b;
                    bool lost = false;
                    try
                    {
                        ThrowForFilter();
                        a = [1];
                        b = [2];
                    }
                    catch (InvalidDataException) when (Flag)
                    {
                        (a, b, lost) = ([], [], true);
                    }
                    return $"{a.Count} {b.Count} {lost}";
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int LocalBeforeFilteredCatch(int value)
            {
                int local = value * 3;
                try
                {
                    ThrowForFilter();
                }
                catch (Exception e) when (e is InvalidDataException)
                {
                }
                return local + value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int IntegerArgumentAfterFilteredCatch(int value)
            {
                try
                {
                    ThrowForFilter();
                }
                catch (Exception e) when (e is InvalidDataException)
                {
                }
                return value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool ArgumentInFilter(string value)
            {
                try
                {
                    ThrowForFilter();
                    return false;
                }
                catch (Exception) when (value == "x")
                {
                    return true;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ArgumentInsideFilteredCatch(string name)
            {
                try
                {
                    ThrowForFilter();
                    return "";
                }
                catch (Exception e) when (e is InvalidDataException or NotSupportedException)
                {
                    return $"{name}: {NameOf(e)}";
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ArgumentInOuterFilteredCatch(string name)
            {
                try
                {
                    return RejectedInnerFilter();
                }
                catch (Exception e) when (e is InvalidDataException)
                {
                    return name + " " + e.Message;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string RejectedInnerFilter()
            {
                try
                {
                    ThrowForFilter();
                    return "";
                }
                catch (Exception e) when (e is NotSupportedException)
                {
                    return "wrong";
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ChangedArgumentsInFilter(int value, string name, bool matches)
            {
                try
                {
                    ThrowForFilter();
                }
                catch (InvalidDataException) when (ChangeFilterArguments(ref value, ref name, matches))
                {
                }
                catch (InvalidDataException)
                {
                }
                return $"{value}: {name}";
            }

            private static bool ChangeFilterArguments(ref int value, ref string name, bool matches)
            {
                value += 7;
                name += "-filter";
                return matches;
            }
        }
        """;
}
