// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Elements at a remainder of an array's length, against desktop .NET: read, written and by reference, of numbers, strings and
// structs, over arrays of one element and several, an empty one and none at all; and the lookalikes whose index may lie past the
// end: a signed remainder, another array's length, the length and one, its low byte, what a method counts in the array, and
// an array that changes after its length was read.
public sealed class RemainderIndexCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void ElementsAtARemainderOfTheLengthMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("RemainderIndex", "NetWasm.Correctness.RemainderIndex", Source, [.. Enumerable.Range(0, 6 * 6)])
        {
            Optimization = optimization,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });

    internal const string Source = """
        #nullable disable
        using System;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.RemainderIndex;

        public struct Entry
        {
            public int Key;
            public string Name;
        }

        public sealed class Table(int[] buckets)
        {
            public int[] Buckets = buckets;
        }

        public static class EntryPoint
        {
            public static int Trace() => 0;

            public static int Run(int input)
            {
                var hash = 17;
                foreach (var character in Text(input)) hash = unchecked(hash * 31 + character);
                return hash;
            }

            public static string Text(int input)
            {
                var number = (input % 6) switch { 0 => 0u, 1 => 1u, 2 => 6u, 3 => 0x7fffffffu, 4 => 0x80000000u, _ => uint.MaxValue };
                var length = (input / 6) switch { 0 => 1, 1 => 2, 2 => 7, 3 => 16, 4 => 0, _ => -1 };
                var text = "";
                for (var kind = 0; kind < 18; kind++) text += Outcome(kind, number, length) + ";";
                return text;
            }

            private static string Outcome(int kind, uint number, int length)
            {
                var numbers = length < 0 ? null : new int[length];
                for (var index = 0; index < length; index++) numbers[index] = index * 3 + 1;
                try
                {
                    var result = Access(kind, number, length, numbers);
                    var sum = 0;
                    if (numbers is not null) foreach (var value in numbers) sum = sum * 5 + value;
                    return result + "/" + sum;
                }
                catch (IndexOutOfRangeException) { return "range"; }
                catch (DivideByZeroException) { return "zero"; }
                catch (NullReferenceException) { return "null"; }
                catch (ArrayTypeMismatchException) { return "type"; }
            }

            private static string Access(int kind, uint number, int length, int[] numbers)
            {
                var names = length < 0 ? null : new string[length];
                for (var index = 0; index < length; index++) names[index] = "n" + index;
                var entries = length < 0 ? null : new Entry[length];
                for (var index = 0; index < length; index++) entries[index] = new Entry { Key = index, Name = "e" + index };
                switch (kind)
                {
                    case 0: return "" + Read(numbers, number);
                    case 1: Write(numbers, number, 100); return "";
                    case 2: Bucket(numbers, number) += 50; return "";
                    case 3: return Name(names, number);
                    case 4: return Named(names, number, "new") + names[0];
                    case 5: return Named(names, number, new Version(1, 2)) + "";
                    case 6: return Rename(entries, number) + entries[0].Name;
                    case 7: return "" + Lookup(new Table(numbers), number);
                    case 8: return "" + Signed(numbers, unchecked((int)number));
                    case 9: return "" + OtherLength(numbers, new int[9], number);
                    case 10: return "" + PastTheEnd(numbers, number);
                    case 11: return "" + Replaced(numbers, number);
                    case 12: return "" + ReplacedByACall(numbers, number);
                    case 13: return "" + Wide(numbers, number);
                    case 14: return "" + Several(numbers, number);
                    case 15: return "" + LowByte(new int[length < 0 ? 0 : length * 40], number);
                    case 16: return "" + Counted(numbers, number);
                    default: return "" + Difference(numbers, number);
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Read(int[] numbers, uint number) => numbers[number % (uint)numbers.Length];

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Write(int[] numbers, uint number, int value) => numbers[number % (uint)numbers.Length] = value;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static ref int Bucket(int[] numbers, uint number) => ref numbers[number % (uint)numbers.Length];

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Name(string[] names, uint number) => names[number % (uint)names.Length];

            // The array holds strings, so any other object is refused.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static object Named(object[] names, uint number, object name)
            {
                names[number % (uint)names.Length] = name;
                return names[number % (uint)names.Length];
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Rename(Entry[] entries, uint number)
            {
                ref var entry = ref entries[number % (uint)entries.Length];
                entry.Name += entry.Key;
                return entries[number % (uint)entries.Length].Name;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Lookup(Table table, uint number)
            {
                var sum = 0;
                for (var step = 0u; step < 5; step++)
                {
                    var buckets = table.Buckets;
                    sum = sum * 3 + buckets[(number + step) % (uint)buckets.Length];
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Signed(int[] numbers, int number) => numbers[number % numbers.Length];

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int OtherLength(int[] numbers, int[] other, uint number) => numbers[number % (uint)other.Length];

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int PastTheEnd(int[] numbers, uint number) => numbers[number % (uint)(numbers.Length + 1)];

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Replaced(int[] numbers, uint number)
            {
                var index = number % (uint)numbers.Length;
                numbers = new int[numbers.Length / 2];
                return numbers[index];
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ReplacedByACall(int[] numbers, uint number)
            {
                var index = number % (uint)numbers.Length;
                Halve(ref numbers);
                return numbers[index];
            }

            private static void Halve(ref int[] numbers) => numbers = numbers[..(numbers.Length / 2)];

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Wide(int[] numbers, ulong number) => numbers[(number << 7) % (ulong)numbers.Length];

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Several(int[] numbers, uint number)
            {
                var length = (uint)numbers.Length;
                return numbers[number % length] + 7 * numbers[(number ^ 5) % length] + 11 * numbers[~number % length];
            }

            // The low byte of a length over 127 is negative, so the remainder may lie past the end.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int LowByte(int[] numbers, uint number) => numbers[number % (uint)(sbyte)numbers.Length];

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Counted(int[] numbers, uint number) => numbers[number % (uint)(int)Count(numbers)];

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Count(int[] numbers) => numbers.LongLength + 3;

            // One below the remainder is below zero for a remainder of zero.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Difference(int[] numbers, uint number) => numbers[(int)(number % (uint)numbers.Length) - 1];
        }
        """;
}
