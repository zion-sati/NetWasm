// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Iterator methods that loop over an IEnumerable<T>, against desktop .NET. The iterator's state says which enumerator is
// still to be disposed, and its handlers read it, so each way out has to leave the state the handler expects: the loop's
// end, a break, and an exception from the source's GetEnumerator, MoveNext, Current and Dispose, from the iterator's own
// code and from the loop that consumes it, each at the first element and at a later one. The source logs every call it
// gets, so an enumerator disposed twice or never shows. The levels are named, as None and O0 fuse nothing.
public sealed class SequenceIteratorCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void IteratorsOverSequencesMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("SequenceIterators", "NetWasm.Correctness.SequenceIterators", Source, [.. Enumerable.Range(0, 14 * 12)])
        {
            Optimization = optimization,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
            // As the SDK sets it.
            FeatureSwitches = ImmutableDictionary<string, bool>.Empty.Add("System.Linq.Enumerable.IsSizeOptimized", false),
        });

    internal const string Source = """
        #nullable disable
        using System;
        using System.Collections;
        using System.Collections.Generic;
        using System.Linq;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.SequenceIterators;

        public sealed class RefusedException(string message) : Exception(message);

        public enum Fault { None, Get, Move, Current, Dispose, Work, Consumer, Break, Cleanup, WorkAndDispose, ConsumerAndDispose, NullElement }

        // Counts from 0, refuses where it is told to, and says what is called on it.
        public sealed class Sequence(int count, Fault fault, int at) : IEnumerable<int>
        {
            public IEnumerator<int> GetEnumerator()
            {
                EntryPoint.Log("get");
                if (fault == Fault.Get) throw new RefusedException("get refused");
                return new Walk(count, fault, at);
            }

            IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

            private sealed class Walk(int count, Fault fault, int at) : IEnumerator<int>
            {
                private int _index = -1;

                public int Current => fault == Fault.Current && _index == at ? throw new RefusedException("current refused") : _index;

                object IEnumerator.Current => Current;

                public bool MoveNext()
                {
                    EntryPoint.Log("move");
                    if (fault == Fault.Move && _index + 1 == at) throw new RefusedException("move refused");
                    return ++_index < count;
                }

                public void Dispose()
                {
                    EntryPoint.Log("dispose");
                    if (fault is Fault.Dispose or Fault.WorkAndDispose or Fault.ConsumerAndDispose) throw new RefusedException("dispose refused");
                }

                public void Reset() => throw new NotSupportedException();
            }
        }

        public static class EntryPoint
        {
            private static string s_log = "";
            private static Fault s_fault;
            private static int s_at;

            public static int Trace() => 0;

            public static int Run(int input)
            {
                s_log = "";
                s_fault = (Fault)(input % 12);
                var shape = input / 12;
                // At the first element, or at a later one.
                s_at = (shape & 1) == 0 ? 0 : 2;
                var source = new Sequence(4, s_fault, s_at);
                try
                {
                    Log((shape >> 1) switch
                    {
                        0 => Own(source).ToString(),
                        1 => Filtered(source).ToString(),
                        2 => TwoDeep(source).ToString(),
                        3 => WithCleanup(source).ToString(),
                        4 => Caught(source),
                        5 => InAWhen(source),
                        _ => OverAQuery(source).ToString(),
                    });
                }
                catch (Exception exception)
                {
                    Log("threw " + Name(exception));
                }
                var hash = 17;
                foreach (var character in s_log) hash = unchecked(hash * 31 + character);
                return hash;
            }

            internal static void Log(string text) => s_log += text + ";";

            private static string Name(Exception exception) => exception switch
            {
                RefusedException => exception.Message,
                NullReferenceException => "nothing to read",
                _ => "another",
            };

            private static int Worked(int number)
            {
                if (s_fault is Fault.Work or Fault.WorkAndDispose && number == s_at) throw new RefusedException("work refused");
                return number * 3;
            }

            private static void Consume(int number)
            {
                if (s_fault is Fault.Consumer or Fault.ConsumerAndDispose && number == s_at * 3) throw new RefusedException("consumer refused");
                if (s_fault == Fault.NullElement && number == s_at * 3) Log(((string)null).Length.ToString());
            }

            private static bool Stops(int number) => s_fault == Fault.Break && number == s_at * 3;

            private static IEnumerable<int> Tripled(IEnumerable<int> numbers)
            {
                foreach (var number in numbers) yield return Worked(number);
            }

            private static IEnumerable<int> NotOne(IEnumerable<int> numbers)
            {
                foreach (var number in numbers)
                {
                    if (number == 1) continue;
                    yield return Worked(number);
                }
                Log("after the loop");
            }

            private static IEnumerable<int> Same(IEnumerable<int> numbers)
            {
                foreach (var number in numbers) yield return number;
            }

            private static IEnumerable<int> Cleaned(IEnumerable<int> numbers)
            {
                try
                {
                    foreach (var number in numbers) yield return Worked(number);
                }
                finally
                {
                    Log("cleanup");
                    if (s_fault == Fault.Cleanup) throw new RefusedException("cleanup refused");
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Own(IEnumerable<int> numbers)
            {
                long sum = 0;
                foreach (var number in Tripled(numbers))
                {
                    if (Stops(number)) break;
                    Consume(number);
                    sum += number;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Filtered(IEnumerable<int> numbers)
            {
                long sum = 0;
                foreach (var number in NotOne(numbers))
                {
                    if (Stops(number)) break;
                    Consume(number);
                    sum += number;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long TwoDeep(IEnumerable<int> numbers)
            {
                long sum = 0;
                foreach (var number in Tripled(Same(numbers)))
                {
                    if (Stops(number)) return -sum - 1;
                    Consume(number);
                    sum += number;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long WithCleanup(IEnumerable<int> numbers)
            {
                long sum = 0;
                foreach (var number in Cleaned(numbers))
                {
                    if (Stops(number)) break;
                    Consume(number);
                    sum += number;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Caught(IEnumerable<int> numbers)
            {
                long sum = 0;
                var caught = "nothing";
                for (var round = 0; round < 2; round++)
                {
                    try
                    {
                        foreach (var number in Tripled(numbers))
                        {
                            if (Stops(number)) break;
                            Consume(number);
                            sum += number;
                        }
                    }
                    catch (RefusedException exception)
                    {
                        caught = exception.Message + " after " + sum;
                    }
                }
                return caught + ", " + sum;
            }

            // A filter runs before the handlers inside it do.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string InAWhen(IEnumerable<int> numbers)
            {
                long sum = 0;
                try
                {
                    foreach (var number in Tripled(numbers))
                    {
                        if (Stops(number)) break;
                        Consume(number);
                        sum += number;
                    }
                }
                catch (Exception exception) when (Asked(exception))
                {
                    return "caught " + Name(exception) + " after " + sum;
                }
                return sum.ToString();
            }

            private static bool Asked(Exception exception)
            {
                Log("asked of " + Name(exception));
                return exception is RefusedException;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long OverAQuery(IEnumerable<int> numbers)
            {
                long sum = 0;
                foreach (var number in Tripled(numbers.Where(static number => number != 1)))
                {
                    if (Stops(number)) break;
                    Consume(number);
                    sum += number;
                }
                return sum;
            }
        }
        """;
}
