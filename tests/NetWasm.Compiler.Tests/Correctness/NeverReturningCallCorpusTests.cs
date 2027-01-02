// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// The code after a call that never returns is left out, and nothing else: the call still runs with all that comes before it, and
// its exception finds the handlers it does on desktop, with the values stored by then. A cast that always throws goes by the same
// rule. At every level that leaves code out.
public sealed class NeverReturningCallCorpusTests(CorrectnessTestRunner runner)
{
    public static TheoryData<FinalWasmOptimization> Levels => [FinalWasmOptimization.O1, FinalWasmOptimization.O3, FinalWasmOptimization.Oz];

    [Theory]
    [MemberData(nameof(Levels))]
    public void ACallThatNeverReturnsDoesWhatItDoesOnDesktop(FinalWasmOptimization optimization) => runner.Run(new(
        "CallsThatNeverReturn" + optimization, "NetWasm.Correctness.CallsThatNeverReturn", Source, [.. Enumerable.Range(0, 22)])
    {
        Optimization = optimization,
        ExecuteOptimizedWasm = true,
        ExecuteWasm64 = true,
    });

    // The result of a call that never returns, tested for null: no value reaches the test, so neither side of it runs. The
    // compiler left both out and then took the test's method for one that runs.
    [Theory]
    [MemberData(nameof(Levels))]
    public void ATestOfAResultThatNeverArrivesCompiles(FinalWasmOptimization optimization) => runner.Run(new(
        "ResultsThatNeverArrive" + optimization, "NetWasm.Correctness.CallsThatNeverReturn", Tests, [.. Enumerable.Range(0, 6)])
    {
        Optimization = optimization,
        ExecuteOptimizedWasm = true,
        ExecuteWasm64 = true,
    });

    private const string Tests = """
            using System;
            using System.Runtime.CompilerServices;

            namespace NetWasm.Correctness.CallsThatNeverReturn;

            public class Maker { public virtual object? Make(int number) => throw new InvalidOperationException("m" + number); }
            public class Second : Maker { public override object? Make(int number) => throw new InvalidOperationException("n"); }
            public class Third : Maker { public override object? Make(int number) => throw new InvalidOperationException("k"); }
            public class OwnMaker { public virtual object? Make(int number) => throw new InvalidOperationException("o" + number); }

            public static class EntryPoint
            {
                private static readonly OwnMaker s_own = new();
                private static readonly Maker[] s_all = [new Maker(), new Second(), new Third()];
                private static int s_sum;

                public static int Trace() => s_sum;

                public static int Run(int input)
                {
                    s_sum = 0;
                    var result = 0;
                    for (var i = 0; i < 3; i++)
                    {
                        result = result * 7 + input switch { 0 => Tested(i), 1 => NullFromDeadCode(i), 2 => AnyOfThree(i), 3 => ThroughDeadCode(i), 4 => InAFinally(i), _ => InAFilter(i) };
                    }
                    return result;
                }

                private static int Tested(int i)
                {
                    try { return Test1(s_own.Make(i), i); }
                    catch (InvalidOperationException) { return 1; }
                }

                private static int NullFromDeadCode(int i)
                {
                    try { s_own.Make(i); return Test2(null, i); }
                    catch (InvalidOperationException) { s_sum += 2; }
                    try { return Test2(s_own.Make(i), i); }
                    catch (InvalidOperationException) { return 3; }
                }

                private static int AnyOfThree(int i)
                {
                    try { return Test3(s_all[i].Make(i), i); }
                    catch (InvalidOperationException failure) { return failure.Message.Length; }
                }

                private static int ThroughDeadCode(int i)
                {
                    try { return Passes(s_own.Make(i), i) + Passes(null, 5); }
                    catch (InvalidOperationException) { return 5; }
                }

                [MethodImpl(MethodImplOptions.NoInlining)] private static int Passes(object? value, int k) => Test4(value, k) + 1;

                private static int InAFinally(int i)
                {
                    try
                    {
                        try { s_sum++; }
                        finally { s_sum += Test5(s_own.Make(i), i); }
                    }
                    catch (InvalidOperationException) { return 6; }
                    return 7;
                }

                private static int InAFilter(int i)
                {
                    try { throw new ArgumentException(); }
                    catch (ArgumentException) when (Test6(s_own.Make(i), i) > 0) { return 8; }
                    catch (ArgumentException) { return 9; }
                }

                [MethodImpl(MethodImplOptions.NoInlining)] private static int Test1(object? value, int k) { if (k == 77) return 1; if (value is null) { s_sum += 3; return s_sum * 5; } return value.GetHashCode() + s_sum; }
                [MethodImpl(MethodImplOptions.NoInlining)] private static int Test2(object? value, int k) { if (k == 78) return 1; if (value is null) { s_sum += 4; return s_sum * 6; } return value.GetHashCode() + s_sum; }
                [MethodImpl(MethodImplOptions.NoInlining)] private static int Test3(object? value, int k) { if (k == 79) return 1; if (value is null) { s_sum += 5; return s_sum * 7; } return value.GetHashCode() + s_sum; }
                [MethodImpl(MethodImplOptions.NoInlining)] private static int Test4(object? value, int k) { if (k == 80) return 1; if (value is null) { s_sum += 6; return s_sum * 8; } return value.GetHashCode() + s_sum; }
                [MethodImpl(MethodImplOptions.NoInlining)] private static int Test5(object? value, int k) { if (k == 81) return 1; if (value is null) { s_sum += 7; return s_sum * 9; } return value.GetHashCode() + s_sum; }
                [MethodImpl(MethodImplOptions.NoInlining)] private static int Test6(object? value, int k) { if (k == 82) return 1; if (value is null) { s_sum += 8; return s_sum * 4; } return value.GetHashCode() + s_sum; }
            }
            """;

    private const string Source = """
            using System;
            using System.Collections.Generic;
            using System.Runtime.CompilerServices;
            using System.Threading.Tasks;

            namespace NetWasm.Correctness.CallsThatNeverReturn;

            public class Maker
            {
                public virtual object Make(int number) => throw new InvalidOperationException("m" + number);
                public virtual void Do(int number) => throw new InvalidOperationException("d" + number);
                public virtual long Count(int number) => throw new InvalidOperationException("c" + number);
                public virtual Pair Two(int number) => throw new InvalidOperationException("t" + number);
                public virtual T Any<T>(T value) => throw new InvalidOperationException("a" + value);
            }

            public struct Pair { public string? Name; public double Weight; }

            // Of two makers one returns.
            public class Chooser { public virtual object? Choose(int number) => throw new InvalidOperationException("no"); }
            public sealed class Giver : Chooser { public override object? Choose(int number) => number == 2 ? null : "given"; }

            public interface IPart { int Part(int number); }
            public struct Broken : IPart { public int Calls; public int Part(int number) { Calls++; throw new InvalidOperationException("p" + number + Calls); } }

            public sealed class Closing(int id) : IDisposable { public void Dispose() => EntryPoint.Note(id); }

            public static class Prepared
            {
                static Prepared() => EntryPoint.Note(6);
                [MethodImpl(MethodImplOptions.NoInlining)] public static object Fail(int number) => throw new InvalidOperationException("s" + number);
            }

            public static class Unprepared
            {
                public static int Value;
                static Unprepared() { EntryPoint.Note(8); throw new NotSupportedException("never ready"); }
                [MethodImpl(MethodImplOptions.NoInlining)] public static int Read() { EntryPoint.Note(9); return Value; }
            }

            public struct Changing { public int A; public void Add() => A++; }

            public static class EntryPoint
            {
                private static readonly Maker s_maker = new();
                private static readonly Chooser[] s_choosers = [new Chooser(), new Giver()];
                private static Maker? s_none;
                private static readonly object s_gate = new();
                private static int s_log;

                public static void Note(int number) => s_log = s_log * 11 + number;

                public static int Trace() => s_log;

                public static int Run(int input)
                {
                    s_log = 0;
                    if (input == 1000) s_none = new Maker();
                    var result = input switch
                    {
                        0 => CaughtInALoop(), 1 => Filtered(), 2 => InAFinally(), 3 => Rethrown(), 4 => UsingAndLock(), 5 => IteratorsFault(),
                        6 => Arguments(), 7 => NullReceiver(), 8 => ClassConstructor(), 9 => FailedClassConstructor(), 10 => Cast(), 11 => Results(),
                        12 => Constrained(), 13 => OneOfTwo(), 14 => EachOther(), 15 => Asynchronous().GetAwaiter().GetResult(), 16 => Loops(),
                        17 => FinallyThatThrows(), 18 => HandlerThatThrows(), 19 => ThroughADelegate(), 20 => AsynchronousIterator().GetAwaiter().GetResult(),
                        _ => NoHandlerHere(),
                    };
                    return result * 31 + s_log;
                }

                private static int CaughtInALoop()
                {
                    var (state, sum, before) = (0, 0, "none");
                    for (var i = 0; i < 4; i++)
                    {
                        try
                        {
                            state = i * 10 + 1;
                            before = "at" + i;
                            if (i == 2) continue;
                            var made = s_maker.Make(i);
                            state = 99;
                            before = made.ToString()!;
                        }
                        catch (InvalidOperationException failure)
                        {
                            sum = sum * 3 + state + before.Length + failure.Message[1];
                        }
                        Note(i);
                    }
                    return sum + state;
                }

                private static int Filtered()
                {
                    var (state, sum) = (0, 0);
                    for (var i = 0; i < 4; i++)
                    {
                        try
                        {
                            state = i;
                            s_maker.Do(i);
                            state = 50;
                        }
                        catch (InvalidOperationException failure) when (Odd(state) && failure.Message == "d" + state)
                        {
                            sum += 100 * state;
                        }
                        catch (Exception)
                        {
                            sum += state + 1;
                        }
                    }
                    return sum;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static bool Odd(int number) { Note(number); return number % 2 == 1; }

                private static int InAFinally()
                {
                    var (state, sum) = (0, 0);
                    for (var i = 0; i < 3; i++)
                    {
                        try
                        {
                            try
                            {
                                state = i + 5;
                                sum += s_maker.Make(i).GetHashCode();
                                state = -1;
                            }
                            finally
                            {
                                Note(state);
                                sum += state * 2;
                            }
                            sum += 1000;
                        }
                        catch (InvalidOperationException)
                        {
                            sum += state;
                        }
                    }
                    return sum;
                }

                private static int Rethrown()
                {
                    var state = 0;
                    try
                    {
                        try
                        {
                            state = 3;
                            s_maker.Do(state);
                            state = 4;
                        }
                        catch (InvalidOperationException)
                        {
                            Note(state);
                            state += 10;
                            throw;
                        }
                    }
                    catch (Exception failure)
                    {
                        return state + failure.Message.Length;
                    }
                    return -1;
                }

                private static int UsingAndLock()
                {
                    var sum = 0;
                    for (var i = 1; i < 3; i++)
                    {
                        try
                        {
                            using var first = new Closing(i);
                            using (new Closing(i + 3))
                            {
                                lock (s_gate) { sum += (int)s_maker.Count(i); }
                            }
                            sum += 1000;
                        }
                        catch (InvalidOperationException)
                        {
                            sum += System.Threading.Monitor.IsEntered(s_gate) ? 100 : 7;
                        }
                    }
                    return sum;
                }

                // The compiler of C# puts the finally of an iterator into a fault block too.
                private static IEnumerable<int> Parts(int until)
                {
                    try
                    {
                        Note(1);
                        yield return 1;
                        Note(2);
                        if (until > 0) s_maker.Do(until);
                        Note(3);
                        yield return 2;
                    }
                    finally
                    {
                        Note(4);
                    }
                }

                private static int IteratorsFault()
                {
                    var sum = 0;
                    try { foreach (var part in Parts(1)) sum = sum * 10 + part; }
                    catch (InvalidOperationException) { sum += 5; }
                    foreach (var part in Parts(0)) sum = sum * 10 + part;
                    return sum;
                }

                private static int Arguments()
                {
                    try
                    {
                        return Three(Noted(1), Noted(2), s_maker.Make(Noted(3)), Noted(4));
                    }
                    catch (InvalidOperationException)
                    {
                        return 12;
                    }
                }

                [MethodImpl(MethodImplOptions.NoInlining)] private static int Noted(int number) { Note(number); return number; }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Three(int first, int second, object? third, int fourth) => third is null ? first + second : fourth;

                private static int NullReceiver()
                {
                    try
                    {
                        s_none!.Do(Noted(5));
                        return 1;
                    }
                    catch (NullReferenceException) { return 2; }
                    catch (InvalidOperationException) { return 3; }
                }

                private static int ClassConstructor()
                {
                    Note(5);
                    try { return Prepared.Fail(Noted(4)) is null ? 1 : 2; }
                    catch (InvalidOperationException failure) { return failure.Message.Length; }
                }

                private static int FailedClassConstructor()
                {
                    var sum = 0;
                    for (var i = 0; i < 2; i++)
                    {
                        try { sum += Unprepared.Read(); }
                        // The constructor's own exception comes here, and desktop's wraps it (docs/spec-deviations.md).
                        catch (Exception failure) { sum += (failure.InnerException ?? failure) is NotSupportedException ? 10 : 20; }
                    }
                    return sum;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static object Changed(int number) { var changing = new Changing { A = number }; changing.Add(); return changing; }

                private static int Cast()
                {
                    var (state, sum) = (0, 0);
                    for (var i = 0; i < 3; i++)
                    {
                        try
                        {
                            state = i + 1;
                            var text = (string)Changed(i);
                            state = 70;
                            sum += Three(1, 2, text, 3);
                        }
                        catch (InvalidCastException) { sum += state; }
                    }
                    return sum;
                }

                // A result of each kind goes nowhere, and what is below it on the stack too.
                private static int Results()
                {
                    var sum = 0;
                    for (var i = 0; i < 4; i++)
                    {
                        try
                        {
                            sum += i switch
                            {
                                0 => Noted(i) + (int)s_maker.Count(i),
                                1 => Noted(i) * s_maker.Two(i).Name!.Length,
                                2 => Noted(i) - s_maker.Any(i),
                                _ => Noted(i) + s_maker.Any("text").Length,
                            };
                        }
                        catch (InvalidOperationException failure) { sum = sum * 5 + failure.Message[0] + failure.Message.Length; }
                    }
                    return sum;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int PartOf<T>(ref T part, int number) where T : IPart => part.Part(number) + 1;

                private static int Constrained()
                {
                    var broken = new Broken();
                    var length = 0;
                    for (var i = 0; i < 2; i++)
                    {
                        try { length += PartOf(ref broken, i); }
                        catch (InvalidOperationException failure) { length = length * 10 + failure.Message[2] - '0'; }
                    }
                    return length + broken.Calls;
                }

                private static int OneOfTwo()
                {
                    var sum = 0;
                    for (var i = 0; i < 4; i++)
                    {
                        try { sum = sum * 10 + Three(1, 3, s_choosers[i % 2 == 0 && i != 2 ? 0 : 1].Choose(i), 6); }
                        catch (InvalidOperationException) { sum = sum * 10 + 9; }
                    }
                    return sum;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Down(int number) { if (number == 0) throw new InvalidOperationException("ground"); Note(1); return Up(number - 1) + 1; }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Up(int number) { Note(2); return Down(number) * 2; }

                private static int EachOther()
                {
                    try { return Down(3); }
                    catch (InvalidOperationException) { return 8; }
                }

                private static async Task<int> FailLater(int number)
                {
                    Note(number);
                    await Task.CompletedTask;
                    s_maker.Do(number);
                    Note(9);
                    return number;
                }

                private static async Task<int> Asynchronous()
                {
                    var task = FailLater(3);
                    // The call gave a task, though its method never returns.
                    Note(task.IsFaulted ? 1 : 2);
                    var state = 4;
                    try
                    {
                        state = 5;
                        state = await task;
                    }
                    catch (InvalidOperationException) { return state; }
                    finally { Note(7); }
                    return 100;
                }

                private static int Loops()
                {
                    var state = 0;
                    try
                    {
                        while (true)
                        {
                            state++;
                            if (state > 3) s_maker.Do(state);
                        }
                    }
                    catch (InvalidOperationException) { return state; }
                }

                private static int FinallyThatThrows()
                {
                    var state = 0;
                    try
                    {
                        try { state = 1; }
                        finally { state += 2; s_maker.Do(state); state += 50; }
                        state += 100;
                    }
                    catch (InvalidOperationException) { state *= 3; }
                    return state;
                }

                private static int HandlerThatThrows()
                {
                    var state = 0;
                    try
                    {
                        try { state = 1; s_maker.Do(1); state = 40; }
                        catch (InvalidOperationException failure) { state += failure.Message.Length; s_maker.Make(state); state = 80; }
                    }
                    catch (InvalidOperationException failure) { return state * 10 + failure.Message[1]; }
                    return state;
                }

                private static int ThroughADelegate()
                {
                    Func<int, object> make = s_maker.Make;
                    var state = 0;
                    foreach (var one in new[] { make, static number => number })
                    {
                        try { state++; state += Three(1, 2, one(state), 5); }
                        catch (InvalidOperationException) { state += 20; }
                    }
                    return state;
                }

                private static async IAsyncEnumerable<int> PartsLater()
                {
                    try
                    {
                        yield return 4;
                        await Task.CompletedTask;
                        s_maker.Do(4);
                        yield return 5;
                    }
                    finally { Note(6); }
                }

                private static async Task<int> AsynchronousIterator()
                {
                    var sum = 0;
                    try { await foreach (var part in PartsLater()) sum = sum * 10 + part; }
                    catch (InvalidOperationException) { sum += 3; }
                    return sum;
                }

                // The exception leaves the method that never returns, and the one that called it.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Middle(int number) { Note(number); var made = s_maker.Make(number); Note(9); return made.GetHashCode(); }

                private static int NoHandlerHere()
                {
                    try { return Middle(2) + 1; }
                    catch (InvalidOperationException) { return 21; }
                }
            }
            """;
}
