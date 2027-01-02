// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness.LinqContracts;

// What every contract program logs through, and the sources, lambdas and iterators its queries are made of.
internal static class LinqContractLog
{
    public const string Source = """
        using System;
        using System.Collections;
        using System.Collections.Generic;

        namespace NetWasm.Correctness.LinqContracts;

        // What happened. A record's event is this number after its case's: event 1205 is case 12's predicate.
        public enum On
        {
            GetEnumerator = 1, MoveNext = 2, Current = 3, Dispose = 4,
            Predicate = 5, Selector = 6, Body = 7, Result = 8,
            Made = 9, Finally = 10, Caught = 11, Parameter = 12, Ended = 13, Step = 14,
        }

        public static class Log
        {
            private static int[] s_ids = new int[64];
            private static long[] s_payloads = new long[64];

            public const int Kind = 3; // An Int64 record.
            public static int Count;
            public static int Case;

            public static int Id(int index) => s_ids[index];
            public static long Payload(int index) => s_payloads[index];
            public static void Clear() => Count = 0;

            public static void Add(On what, long value)
            {
                if (Count == s_ids.Length)
                {
                    Array.Resize(ref s_ids, Count * 2);
                    Array.Resize(ref s_payloads, Count * 2);
                }
                s_ids[Count] = Case * 100 + (int)what;
                s_payloads[Count++] = value;
            }

            public static void Body(long value) => Add(On.Body, value);
            public static void Result(long value) => Add(On.Result, value);
            public static void Result(bool value) => Add(On.Result, value ? 1 : 0);
            public static void Made() => Add(On.Made, 0);
            public static void Step(int value) => Add(On.Step, value);
            public static void Ended() => Add(On.Ended, 0);

            public static void Result(int[] values)
            {
                Add(On.Result, values.Length);
                foreach (var value in values) Add(On.Result, value);
            }

            public static void Result(List<int> values)
            {
                Add(On.Result, values.Count);
                foreach (var value in values) Add(On.Result, value);
            }

            // Which exception, and which parameter it names.
            public static void Raised(Exception exception)
            {
                Add(On.Caught, exception switch
                {
                    ArgumentNullException => 1,
                    ArgumentOutOfRangeException => 2,
                    ArgumentException => 3,
                    OverflowException => 4,
                    NotSupportedException => 5,
                    Stop stop => 100 + stop.Reason,
                    InvalidOperationException => 6,
                    NullReferenceException => 7,
                    InvalidCastException => 8,
                    IndexOutOfRangeException => 9,
                    _ => 10,
                });
                if (exception is ArgumentException { ParamName: { } parameter })
                {
                    long name = 0;
                    foreach (var letter in parameter) name = unchecked(name * 31 + letter);
                    Add(On.Parameter, name);
                }
            }
        }

        // An exception a case throws, telling where from.
        public sealed class Stop : InvalidOperationException
        {
            public readonly int Reason;
            public Stop(int reason) => Reason = reason;
        }

        // Lambdas' work, logged before the answer.
        public static class Ask
        {
            public static bool Odd(int value)
            {
                Log.Add(On.Predicate, value);
                return (value & 1) != 0;
            }

            public static bool Above(int value, int limit)
            {
                Log.Add(On.Predicate, value * 1000L + limit);
                return value > limit;
            }

            public static int Triple(int value)
            {
                Log.Add(On.Selector, value);
                return unchecked(value * 3);
            }

            public static int Next(int value)
            {
                Log.Add(On.Selector, value + 1000000L);
                return unchecked(value + 1);
            }
        }

        // Where a tracked source throws, by the number of the call; none when never reached.
        public sealed class Faults
        {
            public int GetEnumerator = -1;
            public int MoveNext = -1;
            public int Current = -1;
            public int Dispose = -1;
        }

        // A sequence that logs everything asked of it.
        public sealed class Tracked : IEnumerable<int>
        {
            private readonly int[] _values;
            private readonly Faults _faults;
            private int _enumerations;

            public Tracked(params int[] values) : this(new Faults(), values)
            {
            }

            public Tracked(Faults faults, params int[] values)
            {
                _faults = faults;
                _values = values;
            }

            public IEnumerator<int> GetEnumerator()
            {
                Log.Add(On.GetEnumerator, _enumerations);
                if (_faults.GetEnumerator == _enumerations) throw new Stop(1);
                return new Enumerator(_values, _faults, _enumerations++);
            }

            IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

            private sealed class Enumerator(int[] values, Faults faults, int number) : IEnumerator<int>
            {
                private int _index = -1;

                public bool MoveNext()
                {
                    Log.Add(On.MoveNext, number * 1000L + _index + 1);
                    if (faults.MoveNext == _index + 1) throw new Stop(2);
                    if (_index + 1 >= values.Length) return false;
                    _index++;
                    return true;
                }

                public int Current
                {
                    get
                    {
                        Log.Add(On.Current, number * 1000L + _index);
                        if (faults.Current == _index) throw new Stop(3);
                        return values[_index];
                    }
                }

                object IEnumerator.Current => Current;

                public void Dispose()
                {
                    Log.Add(On.Dispose, number);
                    if (faults.Dispose == number) throw new Stop(4);
                }

                public void Reset() => throw new NotSupportedException();
            }
        }

        public static class Iterate
        {
            // An iterator whose body has no protected region.
            public static IEnumerable<int> Plain(int[] values)
            {
                Log.Step(1);
                foreach (var value in values)
                {
                    Log.Step(2);
                    yield return value;
                }
                Log.Step(3);
            }

            // One that cleans up.
            public static IEnumerable<int> Guarded(int[] values)
            {
                try
                {
                    foreach (var value in values) yield return value;
                }
                finally
                {
                    Log.Add(On.Finally, values.Length);
                }
            }
        }
        """;
}
