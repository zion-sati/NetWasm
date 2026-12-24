// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Values nothing reads, and their near misses, against desktop .NET 11 at every level. Values that go (an inlined
// helper's arithmetic, pure Math calls, a floating division by zero, a remainder by a constant, a widened product, a
// store overwritten before any read, a sum a loop keeps beside the one it returns) give desktop's answers; values whose
// computation can throw (a division by zero or of the minimum value by -1, checked arithmetic, an array read out of
// range, a field read through null, Math.Abs of the minimum value, Math.Sign of NaN, Math.Clamp with its bounds
// crossed) throw as desktop does, a static field read runs its type's static constructor, and a call or an inlined
// store to a static field keeps its effect. A local whose address a callee takes, a value read after a branch, a dup's
// copies and the two arms of a conditional keep what is read of them. An object a local holds across collections, an
// array a fixed statement pins while collections run, and a finalizable object that GC.KeepAlive keeps past an unread
// copy of it stay alive, under GC stress too. A store made after a local's address was taken and read only through
// that address, an inlined assignment whose value nothing reads, an inlined `??` whose result nothing reads, and a
// field compared and later incremented (a queue's count, CoreLib's and the program's own) keep what the rest of the
// method reads. A field read or an array's length nothing reads goes where the reference is proven non-null (after a
// null test, after an access that checked it, a delegate's target an inlined static lambda never reads) and a field
// read from a struct value goes; a first read of a null reference, a read after an instance call on null, and a read
// after the checked slot is given null throw as desktop does.
public sealed class DeadValueCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void DeadValuesMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new(
            "DeadValueCorpus",
            "NetWasm.Correctness.DeadValues",
            Source,
            [.. Enumerable.Range(0, 43)])
        {
            Optimization = optimization,
            AllowUnsafe = true,
            ExecuteOptimizedWasm = optimization != FinalWasmOptimization.None,
            ReportAllMismatches = true,
        });

    private const string Source = """
        using System;
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.DeadValues;

        public static class Counter
        {
            public static int Value;
        }

        public static class Initialized
        {
            public static int Value = 5;

            static Initialized() => Counter.Value += 10;
        }

        public sealed class Holder
        {
            public int Value;
        }

        public sealed class Box
        {
            public int Value;
            public int Other;

            public void Nothing() { }
        }

        public struct Pair
        {
            public int X;
            public int Y;
        }

        public sealed class Tally
        {
            private int[] _items = new int[2];
            private int _size;
            private int _tail;
            private int _version;

            public int Size => _size;

            public int Version => _version;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public void Add(int item)
            {
                if (_size == _items.Length)
                {
                    Grow(_size + 1);
                }

                _items[_tail] = item;
                Advance(ref _tail);
                _size++;
                _version++;
            }

            public int Sum()
            {
                var sum = 0;
                for (var index = 0; index < _size; index++) sum += _items[index];
                return sum;
            }

            private void Grow(int capacity)
            {
                var items = new int[Math.Max(capacity, _items.Length * 2)];
                Array.Copy(_items, items, _size);
                _items = items;
                _tail = _size;
            }

            private void Advance(ref int index)
            {
                var next = index + 1;
                index = next == _items.Length ? 0 : next;
            }
        }

        public ref struct Alias(ref int target)
        {
            private readonly ref int _target = ref target;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public readonly int Read() => _target;
        }

        public sealed class Tracked
        {
            public static int Seen;

            ~Tracked() => Seen++;
        }

        public static class EntryPoint
        {
            private static readonly int[] Numbers = [1, 2, 3];

            public static int Run(int input)
            {
                try
                {
                    return input switch
                    {
                        0 => UnreadMix(input),
                        1 => UnreadDivision(input),
                        2 => UnreadDivision(input + 5),
                        3 => UnreadCheckedSum(input),
                        4 => UnreadElement(input),
                        5 => UnreadField(null),
                        6 => UnreadStatic(),
                        7 => UnreadMath(input),
                        8 => OverwrittenStore(input),
                        9 => AddressTaken(input),
                        10 => ReadAfterBranch(input),
                        11 => DupCopies(input),
                        12 => SumBesideSquares(input),
                        13 => UnreadConditional(input),
                        14 => UnreadDivision(int.MinValue + input - 14, -1),
                        15 => UnreadWidened(input),
                        16 => UnreadFloatingDivision(input),
                        17 => UnreadRemainder(input),
                        18 => UnreadCall(),
                        19 => UnreadInlinedStore(),
                        20 => UnreadAbs(int.MinValue + input - 20),
                        21 => UnreadSign(input),
                        22 => UnreadClamp(input),
                        23 => HeldAcrossCollection(input),
                        24 => Pinned(input),
                        25 => KeptAlive(input),
                        26 => StoreAfterAddress(input),
                        27 => UnreadAssignment(input),
                        28 => UnreadCoalesce(input),
                        29 => Queued(input),
                        30 => Tallied(input),
                        31 => DeadReadAfterNullTest(new Box { Value = input }),
                        32 => DeadReadAfterNullTest(null),
                        33 => DeadReadAfterAccess(new Box { Value = input, Other = 2 }),
                        34 => DeadReadAfterAccess(null),
                        35 => TwoDeadReads(null),
                        36 => CallThenDeadRead(null),
                        37 => CallThenDeadRead(new Box()),
                        38 => DeadLengthAfterTest(null),
                        39 => DeadLengthAfterTest(Numbers),
                        40 => DeadStructField(input),
                        41 => FindNegative([3, 5, -2, 7]),
                        42 => ReadAfterReassign(new Box(), input),
                        _ => throw new ArgumentOutOfRangeException(nameof(input)),
                    };
                }
                catch (DivideByZeroException)
                {
                    return -1;
                }
                catch (OverflowException)
                {
                    return -2;
                }
                catch (ArithmeticException)
                {
                    return -6;
                }
                catch (IndexOutOfRangeException)
                {
                    return -4;
                }
                catch (NullReferenceException)
                {
                    return -5;
                }
                catch (ArgumentException)
                {
                    return -7;
                }
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static int Mix(int value) => value * 7 + 3;

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static int Divide(int dividend, int divisor) => dividend / divisor;

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static int CheckedAdd(int left, int right) => checked(left + right);

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static int Element(int[] numbers, int index) => numbers[index];

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static int FieldOf(Holder holder) => holder.Value;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Bump(ref int value) => value += 100;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Count() => ++Counter.Value;

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static int CountInline()
            {
                Counter.Value += 1000;
                return 3;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int UnreadMix(int input)
            {
                _ = Mix(input);
                return input + 1;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int UnreadDivision(int input)
            {
                _ = Divide(10, input - 1);
                return 5;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int UnreadDivision(int dividend, int divisor)
            {
                _ = Divide(dividend, divisor);
                return 6;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int UnreadCheckedSum(int input)
            {
                _ = CheckedAdd(int.MaxValue, input - 2);
                return 7;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int UnreadElement(int input)
            {
                _ = Element(Numbers, input);
                return 8;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int UnreadField(Holder? holder)
            {
                _ = FieldOf(holder!);
                return 9;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int UnreadStatic()
            {
                var before = Counter.Value;
                _ = Initialized.Value;
                return Counter.Value - before;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int UnreadMath(int input)
            {
                _ = Math.Sqrt(input) + Math.Exp(input);
                return 17;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int OverwrittenStore(int input)
            {
                var value = Mix(input);
                value = input + 5;
                return value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int AddressTaken(int input)
            {
                var value = Mix(input);
                Bump(ref value);
                return value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ReadAfterBranch(int input)
            {
                var value = Mix(input);
                if (input > 5) return value;
                return 3;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int DupCopies(int input)
            {
                int copy;
                var value = copy = Mix(input);
                return copy + 1;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumBesideSquares(int input)
            {
                int sum = 0, squares = 0;
                for (var i = 0; i < input + 5; i++)
                {
                    sum += i;
                    squares += i * i;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int UnreadConditional(int input)
            {
                _ = input > 3 ? Mix(input) : Mix(input + 1);
                return 19;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int UnreadWidened(int input)
            {
                _ = (long)input * 3;
                return 21;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int UnreadFloatingDivision(int input)
            {
                _ = 1.0 / (input - 16);
                return 23;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int UnreadRemainder(int input)
            {
                _ = input % 7;
                return 29;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int UnreadCall()
            {
                var before = Counter.Value;
                _ = Count();
                return Counter.Value - before;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int UnreadInlinedStore()
            {
                var before = Counter.Value;
                _ = CountInline();
                return Counter.Value - before;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int UnreadAbs(int value)
            {
                _ = Math.Abs(value);
                return 31;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int UnreadSign(int input)
            {
                _ = Math.Sign(input == 21 ? double.NaN : 1.0);
                return 37;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int UnreadClamp(int input)
            {
                _ = Math.Clamp(input, 10, input - 20);
                return 41;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int HeldAcrossCollection(int input)
            {
                var holder = new Holder { Value = input };
                var copy = holder;
                _ = input * 5;
                var junk = new int[16];
                for (var i = 0; i < 8; i++) junk = new int[16 + i];
                return holder.Value + junk.Length;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static unsafe int Pinned(int input)
            {
                var numbers = new[] { input, 2, 3 };
                fixed (int* first = numbers)
                {
                    _ = first[2] * 7;
                    for (var i = 0; i < 8; i++) _ = new int[32];
                    return first[1] + first[0];
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int KeptAlive(int input)
            {
                Tracked.Seen = 0;
                var tracked = new Tracked();
                var copy = tracked;
                _ = input * 3;
                GC.Collect();
                GC.WaitForPendingFinalizers();
                var seen = Tracked.Seen;
                GC.KeepAlive(tracked);
                return seen + input;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static int StoreInto(ref int target, int value) => target = value;

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static string Pick(string? text) => text ?? "fallback";

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string? MaybeText(int input) => input > 100 ? "text" : null;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int StoreAfterAddress(int input)
            {
                var value = input;
                var alias = new Alias(ref value);
                value = input * 3;
                return alias.Read();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int UnreadAssignment(int input)
            {
                var holder = new Holder();
                _ = StoreInto(ref holder.Value, input * 2);
                return holder.Value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int UnreadCoalesce(int input)
            {
                var text = MaybeText(input);
                _ = Pick(text);
                return (text ?? "abc").Length + input;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Queued(int input)
            {
                var queue = new Queue<int>();
                for (var index = 0; index < input; index++) queue.Enqueue(index * 3);
                var sum = 0;
                while (queue.TryDequeue(out var item)) sum += item;
                return sum + queue.Count;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Tallied(int input)
            {
                var tally = new Tally();
                for (var index = 0; index < input; index++) tally.Add(index + 1);
                return tally.Sum() + tally.Size * 100 + tally.Version;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int DeadReadAfterNullTest(Box? box)
            {
                if (box != null) _ = box.Value;
                return 11;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int DeadReadAfterAccess(Box? box)
            {
                var value = box!.Value;
                _ = box.Other;
                return value + 1;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int TwoDeadReads(Box? box)
            {
                _ = box!.Value;
                _ = box.Other;
                return 12;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CallThenDeadRead(Box? box)
            {
                box!.Nothing();
                _ = box.Value;
                return 13;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int DeadLengthAfterTest(int[]? numbers)
            {
                if (numbers != null) _ = numbers.Length;
                return 14;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int DeadStructField(int input)
            {
                var pair = MakePair(input);
                _ = pair.X;
                return pair.Y;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Pair MakePair(int input) => new() { X = input, Y = input * 2 };

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int FindNegative(int[] numbers) => FindIndex(numbers, static number => number < 0);

            private static int FindIndex(int[] numbers, Func<int, bool> match)
            {
                for (var index = 0; index < numbers.Length; index++)
                {
                    if (match(numbers[index])) return index;
                }

                return -1;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Box? Replace(int input) => input > 100 ? new Box() : null;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ReadAfterReassign(Box box, int input)
            {
                _ = box.Value;
                box = Replace(input)!;
                _ = box.Value;
                return 15;
            }

            public static int Trace() => 0;
        }
        """;
}
