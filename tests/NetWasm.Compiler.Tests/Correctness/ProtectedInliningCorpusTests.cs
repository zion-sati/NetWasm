// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Correctness;

// Methods with try blocks inlined into their callers, against desktop .NET: nested, adjacent and looping blocks; calls
// in a try, catch, finally and filter, in loops and where branches land, and with values of every kind on the stack
// below them; exceptions thrown before, in and after each block and in its handlers; null receivers, constructors,
// locks, async methods and iterators. No level inlines such methods, so the compile asks for it.
public sealed class ProtectedInliningCorpusTests(CorrectnessTestRunner runner)
{
    private const int Shapes = 35;
    private const int Modes = 6;

    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    // Left as calls, the methods with try blocks are still called from inlined ones.
    [InlineData(FinalWasmOptimization.O3, false)]
    public void InlinedTryBlocksMatchDesktop(FinalWasmOptimization optimization, bool inlines = true) =>
        runner.Run(new(
            "ProtectedInliningCorpus",
            "NetWasm.Correctness.ProtectedInlining",
            Source,
            [.. Enumerable.Range(0, Shapes * Modes)])
        {
            Optimization = optimization,
            InlineProtectedMethods = inlines,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });

    // The calls are gone where the callee may move, with its regions in the caller, and every one stays when nothing
    // asks for it.
    [Theory]
    [InlineData("InTry", 2)]
    [InlineData("InCatch", 2)]
    [InlineData("InFinally", 2)]
    [InlineData("InFilter", 2, 1)]
    [InlineData("HoldsNumbers", 3)]
    [InlineData("HoldsReferences", 1)]
    [InlineData("HoldsStructs", 2)]
    [InlineData("HoldsLocals", 2)]
    [InlineData("HoldsAddresses", 4, 4)]
    [InlineData("HoldsSpans", 1)]
    [InlineData("InLoop", 2)]
    [InlineData("StartsLoop", 2)]
    [InlineData("CatchesOpenType", 3)]
    [InlineData("CatchesFiltered", 1, 1)]
    [InlineData("Structs", 1)]
    [InlineData("Constructs", 3)]
    [InlineData("Locks", 2)]
    [InlineData("TwoLevels", 2)]
    public void TheCallsAreReplacedByTheirBodies(string method, int calls, int kept = 0)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("ProtectedInliningShape", Source);
        foreach (var enabled in (bool[])[false, true])
        {
            var result = NetWasmCompiler.Compile(new CompilerOptions(
                assembly, [assets.CoreLib], "NetWasm.Correctness.ProtectedInlining.EntryPoint", "Run", [],
                Optimization: FinalWasmOptimization.O3, OptimizationOverrides: new(InlineProtectedMethods: enabled)));

            // An unrolled loop or a copied finally block makes more calls than the source has.
            if (enabled) Assert.Equal(kept, Calls(result, method));
            else Assert.InRange(Calls(result, method), calls, int.MaxValue);
        }
    }

    private static readonly string[] s_callees =
    [
        "Finally", "Catch", "Nested", "Adjacent", "Rethrown", "Text", "Starts", "CatchesType", "Filtered", "Move", ".ctor", "Locked", "Outer",
    ];

    private static int Calls(CompilationResult result, string name)
    {
        var callers = result.Program.Methods.Values.Where(method =>
            method.Method.DeclaringType.FullName == "NetWasm.Correctness.ProtectedInlining.EntryPoint" && method.Method.Definition.Name == name).ToArray();
        return Assert.Single(callers).Body!.Instructions.Count(static instruction =>
            instruction.Operand is CilOperand.MethodInstance { Value: var called } &&
            called.DeclaringType.FullName?.StartsWith("NetWasm.Correctness.ProtectedInlining", StringComparison.Ordinal) == true &&
            s_callees.Contains(called.Definition.Name));
    }

    private const string Source = """
        #nullable disable
        using System;
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;
        using System.Threading.Tasks;

        namespace NetWasm.Correctness.ProtectedInlining;

        public struct Point
        {
            public int X;
            public long Y;
            public string Name;

            // A constructor and a method with try blocks of their own.
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public Point(int mode)
            {
                X = 3;
                Y = 4;
                Name = "p";
                try
                {
                    EntryPoint.Step(mode, 1);
                    X = 5;
                }
                catch (InvalidOperationException)
                {
                    Y = X * 10;
                }
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public int Move(int mode)
            {
                try
                {
                    X += 7;
                    EntryPoint.Step(mode, 1);
                    X += 11;
                }
                finally
                {
                    Y += X;
                }
                return X;
            }
        }

        public sealed class Counter
        {
            public int Total;

            // Reads its receiver first inside the try block, whose catch must not see the call's null check.
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public int AddGuarded(int mode)
            {
                try
                {
                    Total += 2;
                    EntryPoint.Step(mode, 1);
                }
                catch (NullReferenceException)
                {
                    return -500;
                }
                return 1;
            }

            // The same, behind a method that only forwards its receiver.
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public int AddForwarded(int mode) => AddGuardedOutOfLine(mode);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private int AddGuardedOutOfLine(int mode)
            {
                try
                {
                    Total += 2;
                    EntryPoint.Step(mode, 1);
                }
                catch (NullReferenceException)
                {
                    return -600;
                }
                return 2;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public int AddFirst(int mode)
            {
                Total += 2;
                try
                {
                    EntryPoint.Step(mode, 1);
                }
                finally
                {
                    Total += 3;
                }
                return Total;
            }
        }

        // Suspends every await; EntryPoint.Pump resumes them.
        public sealed class Pause : INotifyCompletion
        {
            public bool IsCompleted => false;
            public Pause GetAwaiter() => this;
            public void OnCompleted(Action continuation) => EntryPoint.Pending.Enqueue(continuation);
            public void GetResult() { }
        }

        public static class EntryPoint
        {
            public static readonly Queue<Action> Pending = new();
            private static readonly object s_gate = new();
            private static int s_log;

            // Every shape under every way to leave it: nothing thrown (0), or an exception from step 1 to 5, caught by most
            // callees where the step is odd and by none where it is even.
            public static int Run(int input)
            {
                s_log = 17;
                Pending.Clear();
                var shape = input / 6;
                var mode = input % 6;
                int result;
                try
                {
                    result = Shape(shape, mode);
                }
                catch (Exception exception)
                {
                    result = 1000 + Code(exception);
                }
                return unchecked(result * 1000003 + s_log);
            }

            public static int Trace() => s_log;

            private static int Code(Exception exception) => exception switch
            {
                InvalidOperationException => 1,
                ArgumentException => 2,
                NullReferenceException => 3,
                DivideByZeroException => 4,
                IndexOutOfRangeException => 5,
                _ => 9,
            };

            private static int Shape(int shape, int mode) => shape switch
            {
                0 => Finally(mode),
                1 => Catch(mode),
                2 => Nested(mode),
                3 => Adjacent(mode),
                4 => Rethrows(mode),
                5 => ManyReturns(mode),
                6 => LoopsInside(mode),
                7 => InTry(mode),
                8 => InCatch(mode),
                9 => InFinally(mode),
                10 => InFilter(mode),
                11 => HoldsNumbers(mode),
                12 => HoldsReferences(mode),
                13 => HoldsStructs(mode),
                14 => HoldsAddresses(mode),
                15 => InLoop(mode),
                16 => StartsLoop(mode),
                17 => BeforeATry(mode),
                18 => CatchesOpenType(mode),
                19 => CatchesFiltered(mode),
                20 => NullReceivers(mode),
                21 => Structs(mode),
                22 => Constructs(mode),
                23 => Locks(mode),
                24 => Recurses(mode, 3),
                25 => Awaits(mode),
                26 => AwaitsInRegions(mode),
                27 => Yields(mode),
                28 => TwoLevels(mode),
                29 => VoidCallees(mode),
                30 => ConditionalCall(mode),
                31 => HoldsAcrossTwo(mode),
                32 => HoldsSpans(mode),
                33 => ImplicitFaults(mode),
                34 => HoldsLocals(mode),
                _ => -1,
            };

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Step(int mode, int step)
            {
                s_log = unchecked(s_log * 31 + step);
                if (mode != step) return step;
                if (step % 2 == 0) throw new ArgumentException("even");
                throw new InvalidOperationException("odd");
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static T Opaque<T>(T value) => value;

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static int Finally(int mode)
            {
                var result = Step(mode, 1);
                try
                {
                    result += Step(mode, 2) * 10;
                }
                finally
                {
                    result += Step(mode, 3) * 100;
                    s_log += result;
                }
                return result + Step(mode, 4) * 1000;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static int Catch(int mode)
            {
                var result = Step(mode, 4);
                try
                {
                    result += Step(mode, 1) * 10;
                    result += Step(mode, 2) * 10;
                }
                catch (InvalidOperationException exception)
                {
                    result += exception.Message.Length * 100 + Step(mode, 3);
                }
                return result + Step(mode, 5) * 1000;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static int Nested(int mode)
            {
                var result = 0;
                try
                {
                    result += Step(mode, 1);
                    try
                    {
                        result += Step(mode, 2) * 10;
                        try
                        {
                            result += Step(mode, 3) * 100;
                        }
                        finally
                        {
                            result += 5000;
                        }
                    }
                    catch (ArgumentException)
                    {
                        result += Step(mode, 5) + 20000;
                    }
                    finally
                    {
                        result += Step(mode, 4);
                    }
                }
                catch (InvalidOperationException)
                {
                    result += 70000;
                }
                return result;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static int Adjacent(int mode)
            {
                var result = 0;
                try { result += Step(mode, 1); }
                catch (InvalidOperationException) { result += 100; }
                try { result += Step(mode, 2); }
                catch (ArgumentException) { result += 200; }
                try { result += Step(mode, 3); }
                finally { result += 400; s_log += result; }
                return result;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static int Rethrows(int mode)
            {
                try
                {
                    return Step(mode, 1) + Step(mode, 2);
                }
                catch (ArgumentException)
                {
                    s_log += 7;
                    throw;
                }
                catch (InvalidOperationException exception)
                {
                    throw new IndexOutOfRangeException("wrapped", exception);
                }
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static int ManyReturns(int mode)
            {
                try
                {
                    if (Step(mode, 1) + mode == 1) return 11;
                    if (Step(mode, 2) + mode == 5) return 12;
                    try
                    {
                        if (Step(mode, 3) + mode == 7) return 13;
                    }
                    finally
                    {
                        s_log += 3;
                    }
                }
                catch (InvalidOperationException)
                {
                    return 14;
                }
                finally
                {
                    s_log += 9;
                }
                return 15;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static int LoopsInside(int mode)
            {
                var total = 0;
                for (var i = 0; i < 6; i++)
                {
                    try
                    {
                        if (i == 1) continue;
                        total += Step(mode, i);
                        if (i == 4) break;
                    }
                    catch (InvalidOperationException)
                    {
                        total += 50;
                        if (i == 3) break;
                    }
                    finally
                    {
                        total += 1000;
                    }
                }
                return total;
            }

            private static int InTry(int mode)
            {
                var result = 1;
                try
                {
                    result += Finally(mode);
                    result += Catch(mode) * 3;
                }
                catch (ArgumentException)
                {
                    result += 90000;
                }
                finally
                {
                    s_log += result;
                }
                return result;
            }

            private static int InCatch(int mode)
            {
                try
                {
                    Step(1, 1);
                    return 0;
                }
                catch (InvalidOperationException exception)
                {
                    var result = Rethrown(mode) + exception.Message.Length;
                    result += Catch(mode);
                    if (result < 0) throw;
                    return result;
                }
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static int Rethrown(int mode)
            {
                try { return Step(mode, 2); }
                catch (ArgumentException) { s_log += 5; return Step(mode, 1) + 40; }
            }

            private static int InFinally(int mode)
            {
                var result = 0;
                try
                {
                    result = Step(mode, 1);
                }
                finally
                {
                    result += Catch(mode);
                    result += Finally(mode) * 2;
                    s_log += result;
                }
                return result;
            }

            private static int InFilter(int mode)
            {
                try
                {
                    return Step(1, 1);
                }
                catch (InvalidOperationException) when (Catch(mode) > 0)
                {
                    return 300 + Catch(mode);
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Mix(int a, long b, double c, float d, short e, bool f, int inlined, uint g) =>
                unchecked((int)(a + b * 3 + (long)(c * 4) + (long)(d * 8) + e * 5 + (f ? 7 : 0) + inlined * 11 + g));

            private static int HoldsNumbers(int mode) =>
                Mix(Opaque(-5), Opaque(1L << 40), Opaque(2.5), Opaque(0.25f), Opaque((short)-300), Opaque(true), Finally(mode), Opaque(4000000000u)) +
                Opaque(3) * Catch(mode) - (Opaque(9) - Nested(mode));

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Join(string a, object b, int[] c, string inlined, string d) => a + b + c.Length + c[1] + inlined + d;

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static string Text(int mode)
            {
                string text = null;
                try
                {
                    for (var i = 0; i < 50; i++) text = new string((char)('a' + i % 20), 200);
                    GC.Collect();
                    Step(mode, 1);
                }
                catch (InvalidOperationException exception)
                {
                    text = exception.Message;
                    GC.Collect();
                }
                return text;
            }

            // The call that takes the locals loaded before the try block runs is inlined too.
            private static int HoldsLocals(int mode)
            {
                var name = new string('n', 3 + mode);
                var count = Opaque(7);
                return Weigh(name, count, Finally(mode)) * 31 + Weigh(name, count, Catch(mode));
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static int Weigh(string name, int count, int value) => name.Length * 1000 + count * value;

            private static int HoldsReferences(int mode)
            {
                var joined = Join(new string('x', 5 + mode), new Version(1, mode), new[] { mode, mode * 2 }, Text(mode), new string('y', 3));
                var hash = joined.Length;
                foreach (var letter in joined) hash = unchecked(hash * 31 + letter);
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Point Make(int value) => new() { X = value, Y = value * 2, Name = value.ToString() };

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Read(Point a, int inlined, Point b) => a.X + (int)a.Y + a.Name.Length + inlined * 7 + b.X * 3 + b.Name.Length;

            private static int HoldsStructs(int mode) => Read(Make(12 + mode), Catch(mode), Make(5)) + Read(Make(1), Finally(mode), Make(100000));

            // Values below the call that are addresses: the call stays one.
            private static int HoldsAddresses(int mode)
            {
                var numbers = new[] { 1, 2, 3 };
                numbers[1] += Catch(mode);
                var point = Make(3);
                point.X = Finally(mode);
                point.Y += Catch(mode);
                ref var third = ref numbers[2];
                third = Catch(mode) + third;
                return numbers[1] + numbers[2] * 3 + point.X + (int)point.Y;
            }

            private static int InLoop(int mode)
            {
                var total = 0;
                for (var i = 0; i < 4; i++)
                {
                    total = total * 3 + Catch(i == 2 ? mode : 0);
                    if (i == mode) total += Adjacent(mode);
                }
                return total;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static void Starts()
            {
                try { s_log = unchecked(s_log * 7 + 1); }
                finally { s_log += 2; }
            }

            // Branches land on the call, whose callee starts with its try block.
            private static int StartsLoop(int mode)
            {
                var turns = 0;
                do
                {
                    Starts();
                    if (turns == 2) Step(mode, 1);
                }
                while (++turns < 4);
                if (mode > 2) turns += 5;
                Starts();
                return turns;
            }

            private static int BeforeATry(int mode)
            {
                Starts();
                try
                {
                    Step(mode, 1);
                }
                catch (InvalidOperationException)
                {
                    Starts();
                    return 1;
                }
                return Last(mode);
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static int Last(int mode)
            {
                if (mode == 0) return 5;
                try { Step(mode, 2); }
                catch (ArgumentException) { if (mode == 2) return 6; }
                return 7;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static int CatchesType<TException, TValue>(int mode, TValue value) where TException : Exception
            {
                TValue kept = default;
                try
                {
                    Step(mode, 1);
                    Step(mode, 2);
                    kept = value;
                }
                catch (TException exception)
                {
                    return exception.Message.Length + 10;
                }
                return kept.GetHashCode();
            }

            private static int CatchesOpenType(int mode)
            {
                var result = CatchesType<InvalidOperationException, int>(mode == 1 ? 1 : 0, 77);
                result += CatchesType<ArgumentException, long>(mode == 2 ? 2 : 0, 1L << 33) * 3;
                return result + CatchesType<ArgumentException, int>(mode, 5) * 7;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static int Filtered(int mode)
            {
                try { return Step(mode, 1) + Step(mode, 2); }
                catch (Exception exception) when (exception.Message == "odd") { return 60; }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CatchesFiltered(int mode) => Filtered(mode) + 1;

            private static int NullReceivers(int mode)
            {
                var counter = mode >= 3 ? null : new Counter();
                var result = 0;
                try { result += counter.AddGuarded(mode); }
                catch (NullReferenceException) { result += 1000; }
                try { result += counter.AddForwarded(mode); }
                catch (NullReferenceException) { result += 2000; }
                try { result += counter.AddFirst(mode); }
                catch (NullReferenceException) { result += 4000; }
                return result + (counter?.Total ?? 0) * 10000;
            }

            private static int Structs(int mode)
            {
                var point = Make(1);
                var result = 0;
                try { result = point.Move(mode); }
                catch (InvalidOperationException) { result = -point.X; }
                return result * 100 + (int)point.Y;
            }

            private static int Constructs(int mode)
            {
                var point = new Point(mode);
                return Read(new Point(mode), 1, new Point(0)) * 3 + point.X * 5 + (int)point.Y;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static int Locked(int mode)
            {
                lock (s_gate)
                {
                    return Step(mode, 1) + Step(mode, 2);
                }
            }

            private static int Locks(int mode)
            {
                var result = 0;
                try { result = Locked(mode); }
                catch (InvalidOperationException) { result = 9; }
                return result + (System.Threading.Monitor.IsEntered(s_gate) ? 1000 : 0) + Locked(0);
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static int Recurses(int mode, int depth)
            {
                if (depth == 0) return Step(mode, 1);
                try { return Recurses(mode, depth - 1) + depth; }
                finally { s_log = unchecked(s_log * 3 + depth); }
            }

            private static T Pump<T>(Task<T> task)
            {
                while (Pending.TryDequeue(out var next)) next();
                return task.GetAwaiter().GetResult();
            }

            private static int Awaits(int mode) => Pump(AwaitsAsync(mode));

            private static async Task<int> AwaitsAsync(int mode)
            {
                var result = Finally(mode == 1 ? 1 : 0);
                await new Pause();
                result = result * 3 + Catch(mode);
                await new Pause();
                return result + Adjacent(mode);
            }

            private static int AwaitsInRegions(int mode) => Pump(AwaitsInRegionsAsync(mode));

            private static async Task<int> AwaitsInRegionsAsync(int mode)
            {
                var result = 1;
                try
                {
                    await new Pause();
                    result += Finally(mode);
                    await new Pause();
                    result += Opaque(2) * Catch(mode);
                }
                catch (ArgumentException)
                {
                    result += Adjacent(mode == 2 ? 0 : 1);
                    await new Pause();
                    result += Catch(1);
                }
                finally
                {
                    await new Pause();
                    result += Catch(0);
                    s_log += result;
                }
                return result;
            }

            private static IEnumerable<int> Values(int mode)
            {
                yield return Finally(mode);
                try
                {
                    yield return Catch(mode);
                    yield return Adjacent(mode);
                }
                finally
                {
                    s_log += Catch(0);
                }
            }

            private static int Yields(int mode)
            {
                var total = 0;
                foreach (var value in Values(mode))
                {
                    total = unchecked(total * 7 + value);
                    if (mode == 5) break;
                }
                return total;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static int Outer(int mode)
            {
                try { return Finally(mode) + Catch(mode); }
                catch (ArgumentException) { return Catch(0) + 1; }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int TwoLevels(int mode)
            {
                try { return Opaque(4) - Outer(mode); }
                finally { s_log += Outer(0); }
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static void Quiet(int mode, ref int seen)
            {
                try { seen += Step(mode, 1); }
                catch (InvalidOperationException) { seen += 30; }
            }

            private static int VoidCallees(int mode)
            {
                var seen = 0;
                Quiet(mode, ref seen);
                Quiet(0, ref seen);
                return seen;
            }

            private static int ConditionalCall(int mode) =>
                Opaque(10) + (mode > 2 ? Finally(mode) : Catch(mode)) * (mode % 2 == 0 ? Opaque(3) : Nested(mode));

            private static int HoldsAcrossTwo(int mode) => Opaque(1000) - (Opaque(100) - (Opaque(10) - Catch(mode)) * Finally(mode));

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Sum(ReadOnlySpan<int> values, int inlined)
            {
                var sum = inlined;
                foreach (var value in values) sum += value;
                return sum;
            }

            private static int HoldsSpans(int mode) => Sum(new int[] { mode, 4, 6 }.AsSpan(1), Catch(mode));

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static int Divides(int[] values, int index, int divisor)
            {
                try { return values[index] / divisor; }
                catch (DivideByZeroException) { return -1; }
                catch (IndexOutOfRangeException) { return -2; }
                finally { s_log += 4; }
            }

            private static int ImplicitFaults(int mode)
            {
                var values = Opaque(new[] { 40, 50 });
                var result = 0;
                for (var i = 0; i < 4; i++) result = result * 5 + Divides(mode == 5 ? null : values, i, mode - i);
                return result;
            }
        }
        """;
}
