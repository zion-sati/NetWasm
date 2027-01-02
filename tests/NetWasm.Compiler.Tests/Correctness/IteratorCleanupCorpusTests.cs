// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Correctness;

// Iterators that clean up (using, lock, finally, foreach over a list) against desktop .NET. An iterator's MoveNext cleans up when
// it throws and so does the foreach around it, and only one of the two is left once both are in one method. Each case is
// something that would tell: how often and when the cleanup runs, after the loop's end, a break, a return, an exception in the
// iterator, the loop or the cleanup itself, and what is left of an iterator that is read on after that.
public sealed class IteratorCleanupCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void IteratorsThatCleanUpMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("IteratorCleanups" + optimization, "NetWasm.Correctness.IteratorCleanups", Source, [.. Enumerable.Range(0, 42)])
        {
            Optimization = optimization,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });

    // MoveNext's own handler is gone where the foreach's finally does the same: no protected block is left inside the loop.
    [Theory]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void ALoopOverAnIteratorThatCleansUpHasNoProtectedBlockInside(FinalWasmOptimization optimization)
    {
        string[] whole = ["SumUsing", "SumLock", "SumFinally", "SumList"];
        using var assets = TestAssets.Create();
        var result = NetWasmCompiler.Compile(new CompilerOptions(assets.CompileOptimizedSource("IteratorCleanups" + optimization, Source),
            [.. assets.Framework], "NetWasm.Correctness.IteratorCleanups.EntryPoint", "Run", [], Optimization: optimization));

        var bodies = result.Program.Methods.Values.Concat(result.Program.ConstructedMethods.Values)
            .Where(body => body.Method.DeclaringType.FullName == "NetWasm.Correctness.IteratorCleanups.EntryPoint" &&
                whole.Contains(body.Method.Definition.Name)).Select(static body => body.Body).ToArray();

        Assert.Equal(whole.Length, bodies.Length);
        Assert.All(bodies, static body =>
        {
            Assert.DoesNotContain(body.ExceptionRegions, static region => region.Kind == CilExceptionRegionKind.Fault);
            Assert.DoesNotContain(body.Instructions, static instruction => instruction.Operation == CilOperation.NewObject &&
                instruction.Operand is CilOperand.MethodInstance { Value.DeclaringType.FullName: { } made } && made.Contains(">d__", StringComparison.Ordinal));
        });
    }

    internal const string Source = """
        #nullable disable
        using System;
        using System.Collections;
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;
        using System.Threading;

        namespace NetWasm.Correctness.IteratorCleanups;

        public sealed class Resource : IDisposable
        {
            private readonly string _name;
            private readonly bool _throws;

            public Resource(string name, bool throws = false)
            {
                (_name, _throws) = (name, throws);
                EntryPoint.Mark("open " + name);
            }

            public int Factor => 3;

            public void Dispose()
            {
                EntryPoint.Mark("close " + _name);
                if (_throws) throw new InvalidOperationException(_name);
            }
        }

        // An iterator of an object, whose finally reads and changes the object.
        public sealed class Counted(int[] values)
        {
            public int Cleaned;
            public int Seen;

            public IEnumerable<int> Read()
            {
                try
                {
                    foreach (var value in values)
                    {
                        Seen++;
                        yield return value;
                    }
                }
                finally
                {
                    Cleaned += Seen * 100 + 1;
                }
            }
        }

        // Has a state and a cleanup of its own that does something each time it runs.
        public sealed class Repeating(int[] values) : IEnumerable<int>, IEnumerator<int>
        {
            private int _index = -1;
            private int _state;

            public int Current => values[_index];
            object IEnumerator.Current => Current;
            public IEnumerator<int> GetEnumerator() => this;
            IEnumerator IEnumerable.GetEnumerator() => this;
            public void Reset() => throw new NotSupportedException();

            public bool MoveNext()
            {
                var done = false;
                try
                {
                    done = ++_index < values.Length && 100 / (values[_index] - 13) != 1000;
                    return done;
                }
                finally
                {
                    if (!done) Dispose();
                }
            }

            public void Dispose()
            {
                _state++;
                EntryPoint.Mark("disposed" + _state);
            }
        }

        // Keeps an enumerator, and disposes it if asked to.
        public sealed class Holder : IDisposable
        {
            public IEnumerator<int> Kept;

            public void Dispose()
            {
                EntryPoint.Mark("holder");
                Kept?.Dispose();
            }
        }

        // An iterator written by hand whose cleanup changes the state of another one of its class.
        public sealed class Paired(int[] values, Paired other) : IEnumerator<int>
        {
            private int _index = -1;
            private int _state = 1;

            public int Current => 100 / (values[_index] - 13);
            object IEnumerator.Current => Current;
            public int State => _state;
            public void Reset() => throw new NotSupportedException();

            public bool MoveNext()
            {
                var moved = false;
                try
                {
                    moved = ++_index < values.Length && Current != 1000;
                    return moved;
                }
                finally
                {
                    if (!moved) Dispose();
                }
            }

            public void Dispose()
            {
                if (_state == 0) return;
                if (other != null) other._state = 0;
                EntryPoint.Mark("paired" + _state);
                if (_state++ > 2) _state = 0;
            }
        }

        public static class EntryPoint
        {
            private static readonly int[] s_values = [5, 2, 9, 4, 7, 7, 1, 21, 8, 3, 30, 11];
            private static readonly int[] s_throwing = [5, 2, 9, 13, 4, 7];
            private static readonly object s_gate = new();
            private static int s_trace;

            public static int Mark(string what)
            {
                foreach (var c in what) s_trace = s_trace * 31 + c;
                return s_trace;
            }

            private static bool Marked(string what)
            {
                Mark(what);
                return true;
            }

            public static int Trace() => 0;

            public static int Run(int input)
            {
                s_trace = 17;
                int result;
                try
                {
                    result = Case(input);
                }
                catch (InvalidOperationException exception)
                {
                    result = Mark("invalid " + exception.Message);
                }
                catch (Exception exception) when (Marked("filter"))
                {
                    result = exception is DivideByZeroException ? -2 : exception is NullReferenceException ? -3 : -4;
                }
                return Mix(result, s_trace);
            }

            private static int Case(int input) => input switch
            {
                0 => SumUsing(s_values),
                1 => SumLock(s_values),
                2 => SumFinally(s_values),
                3 => SumNested(s_values),
                4 => SumList([.. s_values]),
                5 => SumUsing([]),
                6 => IteratorThrows(s_throwing),
                7 => ConsumerThrows(s_throwing),
                8 => Stops(s_values),
                9 => Returns(s_values),
                10 => CleanupThrows(s_values),
                11 => BothThrow(s_throwing),
                12 => ConsumerAndCleanupThrow(s_throwing),
                13 => AfterACleanupThatThrew(s_values),
                14 => NestedThrow(s_throwing),
                15 => InnerCleanupThrows(s_values),
                16 => EachInItsOwn(s_values),
                17 => EachInItsOwn(s_throwing),
                18 => OfAnObject(s_values),
                19 => ByHand(s_values),
                20 => DisposedTwice(s_values),
                21 => InALoop(s_values),
                22 => InATry(s_throwing),
                23 => InAFinally(s_values),
                24 => SumRepeating(s_values),
                25 => SumRepeating(s_throwing),
                26 => OverAnother(s_values),
                27 => OverAnother(s_throwing),
                28 => TwoAtOnce(s_values, s_throwing),
                29 => OfStrings(s_values),
                30 => InTwoProtectedBlocks(s_values),
                31 => InTwoProtectedBlocks(s_throwing),
                32 => ReadAfterwards(s_values),
                33 => SumList(null),
                34 => FromAField(s_values),
                35 => HeldElsewhere(s_values),
                36 => HeldElsewhere(s_throwing),
                37 => ReadAgainAfterAThrow(s_values),
                38 => DisposedByItsResource(s_values),
                39 => ReadInTheFinally(s_values),
                40 => AnotherIteratorsState(s_values),
                41 => AnotherIteratorsState(s_throwing),
                _ => 0,
            };

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumUsing(int[] values)
            {
                var sum = 0;
                foreach (var value in Using(values)) sum += value;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumLock(int[] values)
            {
                var sum = 0;
                foreach (var value in Locked(values)) sum += value + (Monitor.IsEntered(s_gate) ? 1000 : 0);
                return sum + (Monitor.IsEntered(s_gate) ? 1 : 0);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumFinally(int[] values)
            {
                var sum = 0;
                foreach (var value in Guarded(values)) sum += value;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumNested(int[] values)
            {
                var sum = 0;
                foreach (var value in Nested(values)) sum += value;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumList(List<int> values)
            {
                var sum = 0;
                foreach (var value in OddOf(values)) sum += value;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int IteratorThrows(int[] values)
            {
                var sum = 0;
                try
                {
                    foreach (var value in Quotients(values)) sum += value;
                }
                catch (DivideByZeroException)
                {
                    return Mix(sum, Mark("caught"));
                }
                return -1;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ConsumerThrows(int[] values)
            {
                var sum = 0;
                foreach (var value in Using(values)) sum += 100 / (value - 39);
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Stops(int[] values)
            {
                var sum = 0;
                foreach (var value in Using(values))
                {
                    if (value > 20) break;
                    sum += value;
                }
                return Mix(sum, Mark("after"));
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Returns(int[] values)
            {
                foreach (var value in Guarded(values)) if (value == 7) return value;
                return -1;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CleanupThrows(int[] values)
            {
                var sum = 0;
                foreach (var value in Failing(values)) sum += value;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int BothThrow(int[] values)
            {
                var sum = 0;
                foreach (var value in Failing(values)) sum += value;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ConsumerAndCleanupThrow(int[] values)
            {
                var sum = 0;
                foreach (var value in Failing(values)) sum += 100 / (value - 2);
                return sum;
            }

            // The enumerator is still there after its cleanup threw.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int AfterACleanupThatThrew(int[] values)
            {
                var read = Failing(values).GetEnumerator();
                var sum = 0;
                try
                {
                    try
                    {
                        while (read.MoveNext()) if ((sum += read.Current) > 20) break;
                    }
                    finally
                    {
                        read.Dispose();
                    }
                }
                catch (InvalidOperationException)
                {
                    sum = Mix(sum, read.MoveNext() ? 1 : 0);
                    read.Dispose();
                }
                return Mix(sum, read.Current);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int NestedThrow(int[] values)
            {
                var sum = 0;
                try
                {
                    foreach (var value in Nested(values)) sum += value;
                }
                catch (DivideByZeroException) when (Marked("seen"))
                {
                    sum = -sum;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int InnerCleanupThrows(int[] values)
            {
                var sum = 0;
                foreach (var value in NestedFailing(values)) sum += value;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int EachInItsOwn(int[] values)
            {
                var sum = 0;
                foreach (var value in Each(values)) sum = Mix(sum, value);
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int OfAnObject(int[] values)
            {
                var counted = new Counted(values);
                var sum = 0;
                foreach (var value in counted.Read()) sum += value;
                foreach (var value in counted.Read()) if ((sum += value) > 120) break;
                return Mix(Mix(sum, counted.Seen), counted.Cleaned);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ByHand(int[] values)
            {
                var sum = 0;
                using (var read = Using(values).GetEnumerator())
                {
                    while (read.MoveNext()) sum += read.Current;
                    sum = Mix(sum, read.MoveNext() ? 1 : 0);
                }
                return Mix(sum, Mark("after"));
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int DisposedTwice(int[] values)
            {
                var read = Guarded(values).GetEnumerator();
                read.MoveNext();
                read.Dispose();
                read.Dispose();
                var never = Guarded(values).GetEnumerator();
                never.Dispose();
                return Mix(read.MoveNext() ? 1 : 0, never.MoveNext() ? 1 : 0);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int InALoop(int[] values)
            {
                var sum = 0;
                for (var i = 0; i < 4; i++)
                {
                    foreach (var value in Guarded(values))
                    {
                        if (value == i) break;
                        sum += value;
                    }
                    Mark("round" + i);
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int InATry(int[] values)
            {
                var sum = 0;
                for (var i = 0; i < 2; i++)
                {
                    try
                    {
                        foreach (var value in Quotients(values)) sum += value;
                    }
                    catch (DivideByZeroException) when (i == 0)
                    {
                        sum = Mix(sum, Mark("first"));
                    }
                    finally
                    {
                        Mark("round" + i);
                    }
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int InAFinally(int[] values)
            {
                var sum = 0;
                try
                {
                    foreach (var value in Guarded(values)) sum += value;
                }
                finally
                {
                    foreach (var value in Using(values)) sum = Mix(sum, value);
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumRepeating(int[] values)
            {
                var sum = 0;
                foreach (var value in new Repeating(values)) sum += value;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int OverAnother(int[] values)
            {
                var sum = 0;
                foreach (var value in Doubled(Quotients(values))) sum += value;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int TwoAtOnce(int[] left, int[] right)
            {
                var sum = 0;
                foreach (var a in Using(left)) foreach (var b in Guarded(right)) sum += a * b;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int OfStrings(int[] values)
            {
                var hash = 0;
                foreach (var text in Texts(values)) hash = Mix(hash, text?.Length ?? -1);
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int InTwoProtectedBlocks(int[] values)
            {
                var sum = 0;
                foreach (var value in OneAfterAnother(values)) sum += value;
                return sum;
            }

            // What the iterator changed in its caller's array is read after it.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ReadAfterwards(int[] values)
            {
                var log = new int[3];
                var sum = 0;
                foreach (var value in Logged(values, log)) if ((sum += value) > 30) break;
                return Mix(Mix(sum, log[0]), Mix(log[1], log[2]));
            }

            private static IEnumerable<int> s_kept;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int FromAField(int[] values)
            {
                s_kept = Guarded(values);
                var sum = 0;
                foreach (var value in s_kept) sum += value;
                foreach (var value in s_kept) sum = Mix(sum, value);
                return sum;
            }

            // Another object still has the iterator when its cleanup has thrown.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int HeldElsewhere(int[] values)
            {
                var holder = new Holder();
                var sum = 0;
                try
                {
                    var read = Failing(values).GetEnumerator();
                    holder.Kept = read;
                    try
                    {
                        while (read.MoveNext()) if ((sum += read.Current) > 20) break;
                    }
                    finally
                    {
                        read.Dispose();
                    }
                }
                catch (InvalidOperationException)
                {
                    sum = Mix(sum, holder.Kept.MoveNext() ? 1 : 0);
                    holder.Dispose();
                }
                return Mix(sum, holder.Kept.Current);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ReadAgainAfterAThrow(int[] values)
            {
                var source = Failing(values);
                var sum = 0;
                for (var i = 0; i < 2; i++)
                {
                    try
                    {
                        foreach (var value in source) sum += value;
                    }
                    catch (InvalidOperationException)
                    {
                        sum = Mix(sum, Mark("again" + i));
                    }
                }
                return Mix(sum, ReferenceEquals(source, source.GetEnumerator()) ? 1 : 0);
            }

            // What the iterator cleans up cleans up the iterator.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int DisposedByItsResource(int[] values)
            {
                var holder = new Holder();
                var read = Held(values, holder).GetEnumerator();
                holder.Kept = read;
                var sum = 0;
                try
                {
                    while (read.MoveNext()) sum += read.Current;
                }
                finally
                {
                    read.Dispose();
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ReadInTheFinally(int[] values)
            {
                var read = Using(values).GetEnumerator();
                var sum = 0;
                try
                {
                    while (read.MoveNext()) if ((sum += read.Current) > 60) break;
                }
                finally
                {
                    read.Dispose();
                    sum = Mix(sum, read.Current + (read.MoveNext() ? 1 : 0));
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int AnotherIteratorsState(int[] values)
            {
                var other = new Paired(values, null);
                var sum = 0;
                try
                {
                    using var read = new Paired(values, other);
                    while (read.MoveNext()) sum += read.Current;
                }
                catch (DivideByZeroException)
                {
                    Mark("caught");
                }
                return Mix(sum, other.State);
            }

            private static IEnumerable<int> Held(int[] values, Holder holder)
            {
                using (holder)
                {
                    foreach (var value in values) yield return value;
                }
            }

            private static IEnumerable<int> Using(int[] values)
            {
                using var resource = new Resource("one");
                foreach (var value in values) if ((value & 1) != 0) yield return value * resource.Factor;
            }

            private static IEnumerable<int> Locked(int[] values)
            {
                lock (s_gate)
                {
                    foreach (var value in values) if ((value & 1) != 0) yield return value;
                }
            }

            private static IEnumerable<int> Guarded(int[] values)
            {
                try
                {
                    foreach (var value in values) if ((value & 1) != 0) yield return value;
                }
                finally
                {
                    Mark("finally");
                }
            }

            private static IEnumerable<int> Quotients(int[] values)
            {
                try
                {
                    foreach (var value in values) yield return 100 / (value - 13);
                }
                finally
                {
                    Mark("finally");
                }
            }

            private static IEnumerable<int> Nested(int[] values)
            {
                using (new Resource("outer"))
                {
                    yield return 1000;
                    using (new Resource("inner"))
                    {
                        foreach (var value in values) yield return 100 / (value - 13);
                    }
                    yield return 2000;
                }
            }

            private static IEnumerable<int> NestedFailing(int[] values)
            {
                using (new Resource("outer"))
                {
                    using (new Resource("inner", true))
                    {
                        foreach (var value in values) yield return value;
                    }
                    yield return 2000;
                }
            }

            private static IEnumerable<int> Failing(int[] values)
            {
                using (new Resource("failing", true))
                {
                    foreach (var value in values) yield return 100 / (value - 13);
                }
            }

            private static IEnumerable<int> Each(int[] values)
            {
                foreach (var value in values)
                {
                    using (new Resource("v" + value)) yield return 100 / (value - 13);
                }
            }

            private static IEnumerable<int> OddOf(List<int> values)
            {
                foreach (var value in values) if ((value & 1) != 0) yield return value;
            }

            private static IEnumerable<int> Doubled(IEnumerable<int> values)
            {
                try
                {
                    foreach (var value in values) yield return value * 2;
                }
                finally
                {
                    Mark("doubled");
                }
            }

            private static IEnumerable<string> Texts(int[] values)
            {
                using var resource = new Resource("texts");
                foreach (var value in values) yield return value > 20 ? null : new string('x', value);
            }

            private static IEnumerable<int> OneAfterAnother(int[] values)
            {
                try
                {
                    foreach (var value in values) if (value > 4) yield return value;
                }
                finally
                {
                    Mark("first");
                }
                using (new Resource("second"))
                {
                    foreach (var value in values) yield return 100 / (value - 13);
                }
            }

            private static IEnumerable<int> Logged(int[] values, int[] log)
            {
                var count = 0;
                try
                {
                    foreach (var value in values)
                    {
                        log[0]++;
                        count += value;
                        yield return value;
                    }
                }
                finally
                {
                    log[1] = count;
                    log[2]++;
                }
            }

            private static int Mix(int hash, int value) => unchecked(hash * 31 + value);
        }
        """;
}
