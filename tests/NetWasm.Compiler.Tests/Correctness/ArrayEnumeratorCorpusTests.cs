// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// The enumerator Array.GetEnumerator returns, against desktop .NET, for arrays of references, numbers, structs, nullables,
// enums and arrays, empty ones, ones of several dimensions and one that does not start at zero, held as Array, IEnumerable
// and IList: what Current says before the first element and after the last, going back to the start at the end and in the
// middle, a copy that goes on by itself, an array changed on the way, and what else the enumerator is.
public sealed class ArrayEnumeratorCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void ArrayEnumeratorsMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("ArrayEnumerators", "NetWasm.Correctness.ArrayEnumerators", Source, [.. Enumerable.Range(0, 78)])
        {
            Optimization = optimization,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });

    internal const string Source = """
        #nullable disable
        using System;
        using System.Collections;
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.ArrayEnumerators;

        public struct Pair(int left, string right)
        {
            public int Left = left;
            public string Right = right;

            public override readonly string ToString() => Left + "=" + Right;
        }

        public enum Level : short { Low = 3, High = 700 }

        public static class EntryPoint
        {
            private static string s_log = "";

            public static int Trace() => 0;

            public static int Run(int input)
            {
                var hash = 17;
                foreach (var character in Text(input)) hash = unchecked(hash * 31 + character);
                return hash;
            }

            public static string Text(int input)
            {
                s_log = "";
                var array = Make(input / 6);
                switch (input % 6)
                {
                    case 0: Walk(array.GetEnumerator()); break;
                    case 1: Walk(((IEnumerable)array).GetEnumerator()); break;
                    case 2: Walk(((IList)array).GetEnumerator()); break;
                    case 3: Copied(array); break;
                    case 4: Changed(array); break;
                    default: Kinds(array); break;
                }
                return s_log;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Array Make(int kind)
            {
                switch (kind)
                {
                    case 0: return new object[] { 1, "two", null, 4.5 };
                    case 1: return new int[] { 7, 8, 9 };
                    case 2: return new string[] { "a", null, "c" };
                    case 3: return new Pair[] { new(1, "x"), new(2, "y") };
                    case 4: return new object[0];
                    case 5: return new int[0];
                    case 6: return new int[,] { { 1, 2, 3 }, { 4, 5, 6 } };
                    case 7: return new string[2, 1, 2] { { { "p", "q" } }, { { "r", null } } };
                    case 8: return new int?[] { 1, null, 3 };
                    case 9: return new Level[] { Level.High, Level.Low };
                    case 10: return new int[][] { new[] { 1 }, new[] { 2, 3 } };
                    case 11: return Array.CreateInstance(typeof(long), new[] { 3 }, new[] { 5 });
                    default: return new string[1, 0];
                }
            }

            private static void Log(string text) => s_log += text + ";";

            private static string Show(object value) => value switch
            {
                null => "null",
                int[] items => "array of " + items.Length,
                Level level => "level " + (int)level,
                double number => number > 4 ? "large" : "small",
                _ => value.ToString(),
            };

            private static void Read(IEnumerator items)
            {
                try
                {
                    Log(Show(items.Current));
                }
                catch (InvalidOperationException error)
                {
                    Log(error.Message);
                }
            }

            // Read before the first element, at each and after the last, and go round again.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Walk(IEnumerator items)
            {
                for (var round = 0; round < 2; round++)
                {
                    Read(items);
                    while (items.MoveNext())
                    {
                        Read(items);
                        Read(items);
                    }
                    Read(items);
                    Log(items.MoveNext() + "");
                    Read(items);
                    try
                    {
                        items.Reset();
                        Log("reset");
                    }
                    catch (Exception error)
                    {
                        Log("no reset: " + (error is NotSupportedException));
                    }
                }
                // Back to the start from the middle.
                items.MoveNext();
                items.Reset();
                Read(items);
                Log(items.MoveNext() + "");
                Read(items);
            }

            // A copy of the enumerator goes on by itself from where it was made.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Copied(Array array)
            {
                var items = array.GetEnumerator();
                items.MoveNext();
                if (items is not ICloneable copied)
                {
                    Log("no copies");
                    return;
                }
                var copy = (IEnumerator)copied.Clone();
                Read(copy);
                Log(items.MoveNext() + "");
                Read(items);
                Read(copy);
                while (copy.MoveNext()) Read(copy);
                Read(copy);
                Read(items);
            }

            // The enumerator reads the array itself, so it sees a change.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Changed(Array array)
            {
                var items = array.GetEnumerator();
                while (items.MoveNext())
                {
                    Array.Clear(array);
                    Read(items);
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Kinds(Array array)
            {
                var items = array.GetEnumerator();
                Log((items is IDisposable) + " " + (items is ICloneable) + " " + (items is IEnumerator<object>) + " " + (items is IEnumerator<int>) + " " +
                    (items == array.GetEnumerator()));
                var count = 0;
                foreach (var item in array) count += item is null ? 100 : 1;
                Log(count + "");
            }
        }
        """;
}
