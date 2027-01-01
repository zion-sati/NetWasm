// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Arrays that loops read after a store to their local, against desktop .NET: accessed right after the store, first read by the
// loop itself, stored twice, stored in one arm, replaced while the old one is still in use, entered by a jump and walked by a
// loop that tests last; over none at all, an empty one and several lengths.
public sealed class ArrayReadOnceCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void ArraysReadByLoopsMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("ArrayReadOnce", "NetWasm.Correctness.ArrayReadOnce", Source, [.. Enumerable.Range(0, 5 * 5)])
        {
            Optimization = optimization,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });

    private const string Source = """
        #nullable disable
        using System;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.ArrayReadOnce;

        public sealed class Holder
        {
            public int[] First;
            public int[] Second;
            public string[] Names;
            public int Steps;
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
                var text = "";
                for (var kind = 0; kind < 15; kind++)
                {
                    var holder = new Holder { First = Make(input % 5, 3), Second = Make(input / 5, 50), Names = Names(input % 5) };
                    try { text += Do(kind, holder); }
                    catch (NullReferenceException) { text += "null"; }
                    catch (IndexOutOfRangeException) { text += "range"; }
                    text += "/" + holder.Steps + ";";
                }
                return text;
            }

            private static int[] Make(int size, int start)
            {
                if (size == 0) return null;
                var numbers = new int[size switch { 1 => 0, 2 => 1, 3 => 4, _ => 9 }];
                for (var index = 0; index < numbers.Length; index++) numbers[index] = start + index * index;
                return numbers;
            }

            private static string[] Names(int size)
            {
                var numbers = Make(size, 1);
                if (numbers == null) return null;
                var names = new string[numbers.Length];
                for (var index = 0; index < names.Length; index++) names[index] = "n" + numbers[index];
                return names;
            }

            private static int Do(int kind, Holder holder) => kind switch
            {
                0 => LoopRightAfter(holder),
                1 => AccessThenLoop(holder),
                2 => OtherArrayBetween(holder),
                3 => StoredTwice(holder),
                4 => OneArm(holder, holder.Second is { Length: > 1 }),
                5 => ReadInOneArm(holder, holder.Second is { Length: > 1 }),
                6 => OldArrayInUse(holder),
                7 => TestedLast(holder),
                8 => Entered(holder, holder.Second is { Length: > 1 }),
                9 => Argument(holder.First, holder),
                10 => NeverReached(holder, holder.Second is { Length: > 1 } ? 2 : 0),
                11 => Written(holder),
                12 => Strings(holder),
                13 => Nested(holder),
                _ => StoreThenCall(holder),
            };

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int LoopRightAfter(Holder holder)
            {
                var sum = 0;
                holder.Steps++;
                var numbers = holder.First;
                for (var index = 0; index < numbers.Length; index++) sum += numbers[index];
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int AccessThenLoop(Holder holder)
            {
                var numbers = holder.First;
                var sum = numbers[holder.Steps++];
                for (var index = sum & 1; (uint)index < (uint)numbers.Length; index += 2) sum += numbers[index];
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int OtherArrayBetween(Holder holder)
            {
                var numbers = holder.First;
                var others = holder.Second;
                var sum = others.Length;
                holder.Steps++;
                for (var index = 0; index < numbers.Length; index++) sum += numbers[index] * others[index % others.Length];
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int StoredTwice(Holder holder)
            {
                var numbers = holder.First;
                var sum = 0;
                for (var index = 0; index < numbers.Length; index++) sum += numbers[index];
                holder.Steps++;
                numbers = holder.Second;
                for (var index = 0; index < numbers.Length; index++) sum = sum * 3 + numbers[index];
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int OneArm(Holder holder, bool second)
            {
                var numbers = holder.First;
                if (second) { numbers = holder.Second; holder.Steps += numbers.Length; }
                var sum = 0;
                for (var index = 0; index < numbers.Length; index++) sum += numbers[index];
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ReadInOneArm(Holder holder, bool read)
            {
                var numbers = holder.First;
                var sum = 1;
                if (read) sum = numbers[0];
                holder.Steps++;
                for (var index = 0; index < numbers.Length; index++) sum += numbers[index];
                return sum;
            }

            // The access takes the array loaded before the store, the loop the one stored.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int OldArrayInUse(Holder holder)
            {
                var numbers = holder.First;
                var sum = numbers[(numbers = holder.Second).Length - 1];
                for (var index = 0; index < numbers.Length; index++) sum = sum * 5 + numbers[index];
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int TestedLast(Holder holder)
            {
                var numbers = holder.First;
                int index = 0, sum = 0;
                do { holder.Steps++; sum += numbers[index++]; } while (index < numbers.Length);
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Entered(Holder holder, bool jump)
            {
                int index = 0, sum = 0;
                var numbers = holder.First;
                if (jump) goto add;
            test:
                if (index >= numbers.Length) return sum;
                sum += numbers[index];
            add:
                sum += 7;
                index++;
                holder.Steps++;
                if (sum < 40) goto test;
                numbers = holder.Second;
                if (index < 30) goto add;
                return sum + numbers.Length;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Argument(int[] numbers, Holder holder)
            {
                var sum = 0;
                for (var index = 0; index < numbers.Length; index++) sum += numbers[index];
                numbers = holder.Second;
                for (var index = 0; index < numbers.Length; index++) sum += numbers[index];
                return sum;
            }

            // The loop tests something else before it reads the array, which may be null.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int NeverReached(Holder holder, int rounds)
            {
                var sum = 0;
                var numbers = holder.First;
                for (var index = 0; index < rounds && index < numbers.Length; index++) { holder.Steps++; sum += numbers[index]; }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Written(Holder holder)
            {
                var numbers = holder.First;
                for (var index = 0; index < numbers.Length; index++) numbers[index] = index * 11;
                numbers[numbers.Length / 2] += 5;
                var sum = 0;
                foreach (var number in holder.First) sum = sum * 7 + number;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Strings(Holder holder)
            {
                var names = holder.Names;
                var sum = names[^1].Length;
                foreach (var name in names) { GC.Collect(); sum += name.Length + name[^1]; }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Nested(Holder holder)
            {
                var sum = 0;
                for (var round = 0; round < 3; round++)
                {
                    var numbers = round == 1 ? holder.Second : holder.First;
                    holder.Steps++;
                    for (var index = 0; index < numbers.Length; index++) sum = sum * 3 + numbers[index];
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int StoreThenCall(Holder holder)
            {
                var numbers = holder.First;
                Step(holder);
                var sum = 0;
                for (var index = 0; index < numbers.Length; index++) sum += numbers[index];
                return sum + holder.First.Length;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Step(Holder holder)
            {
                holder.Steps++;
                if (holder.First != null) holder.First = new int[2];
            }
        }
        """;
}
