// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Calls through an interface where some of the classes never allocate and one collects, against desktop .NET. What the caller
// alone holds must live through the class that collects, whichever ran before it, and wherever the caller keeps it: in a
// local, on the evaluation stack, in a struct, behind a reference into an array, or in a frame further up.
public sealed class IdleTargetCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void WhatTheCallerHoldsLivesThroughTheClassThatCollects(FinalWasmOptimization optimization) =>
        runner.Run(new("IdleTarget", "NetWasm.Correctness.IdleTarget", Source, [.. Enumerable.Range(0, 15)])
        {
            Optimization = optimization,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });

    private const string Source = """
        #nullable disable
        using System;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.IdleTarget;

        public interface IStep
        {
            int Do(int value);
            Pair Both(int value);
        }

        public struct Pair { public int A; public string Text; public long B; }

        // Never allocates.
        public sealed class Idle : IStep
        {
            public int Do(int value) => value * 3 + 1;
            public Pair Both(int value) => new Pair { A = value, B = value * 5L };
        }

        // Neither does this one.
        public sealed class Adding(int by) : IStep
        {
            public int Do(int value) => value + by;
            public Pair Both(int value) => new Pair { A = value + by };
        }

        // The only class whose methods collect, and write over what was freed: with a second one every caller would store what it
        // holds ahead of the call.
        public sealed class Collecting(bool fails) : IStep
        {
            public int Do(int value)
            {
                var result = EntryPoint.Overwrite(value);
                return fails ? throw new InvalidOperationException("step " + value) : result;
            }

            public Pair Both(int value) => new Pair { A = EntryPoint.Overwrite(value), Text = value.ToString() };
        }

        public sealed class Node(int value, Node next)
        {
            public int Value = value;
            public Node Next = next;
            public int Sum() { var sum = 0; for (var node = this; node != null; node = node.Next) sum = sum * 7 + node.Value; return sum; }
        }

        public static class EntryPoint
        {
            private static object s_kept;
            private static IStep s_step;
            public static int Trace() => 0;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Overwrite(int value)
            {
                GC.Collect();
                for (var round = 0; round < 40; round++) s_kept = new Node(-1000 - round, new Node(-2000, null));
                var filler = new int[64];
                Array.Fill(filler, -5);
                s_kept = filler;
                GC.Collect();
                return value * 2 + filler.Length;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Node Make(int value) => new(value, new(value + 1, new(value + 2, null)));

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static IStep[] Steps(string order)
            {
                var steps = new IStep[order.Length];
                for (var index = 0; index < order.Length; index++)
                    steps[index] = order[index] switch { 'i' => new Idle(), 'a' => new Adding(index + 2), var kind => new Collecting(kind == 'f') };
                return steps;
            }

            // One call, on one object of the caller's.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Once(IStep step, int value)
            {
                var node = Make(value);
                var result = step.Do(value);
                return result * 31 + node.Sum();
            }

            // Calls one after the other: an earlier call may have stored the object, or not.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Several(IStep first, IStep second, IStep third, int value)
            {
                var node = Make(value);
                var result = first.Do(value);
                var other = Make(result);
                result = result * 5 + second.Do(result);
                node = new(result, node);
                result = result * 5 + third.Do(result);
                return result * 31 + node.Sum() + other.Sum();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Loop(IStep[] steps, int value)
            {
                var first = Make(value);
                var result = 0;
                Node last = null;
                foreach (var step in steps)
                {
                    result = result * 3 + step.Do(value + result % 10);
                    last = new(result, last);
                }
                return result + first.Sum() * 3 + last.Sum();
            }

            // Several frames of one method, each with an object of its own.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Nested(IStep[] steps, int depth)
            {
                if (depth == steps.Length) return 1;
                var node = Make(depth * 10);
                var below = Nested(steps, depth + 1);
                var result = steps[depth].Do(below % 1000);
                return below * 3 + result + node.Sum();
            }

            // The object is only on the evaluation stack.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int OnTheStack(IStep step, int value) => Add(Make(value), step.Do(value), Make(value + 5));

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Add(Node left, int value, Node right) => left.Sum() * 3 + value + right.Sum();

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int InAStruct(IStep step, int value)
            {
                var pair = new Pair { A = value, Text = "text" + value };
                var made = step.Both(value);
                return pair.Text.Length * 100 + pair.Text[^1] + made.A + (int)made.B + (made.Text ?? "none").Length;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int IntoAnArray(IStep step, int value)
            {
                ref var element = ref new int[] { value, value + 1, value + 2 }[1];
                var result = step.Do(value);
                element += result;
                return element;
            }

            // A handler here reads the object after the call threw.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Caught(IStep step, int value)
            {
                var node = Make(value);
                var result = 0;
                try { result = step.Do(value); }
                catch (InvalidOperationException failure) when (node.Sum() > 0) { result = failure.Message.Length + node.Sum(); }
                finally { result += node.Value; }
                return result * 31 + node.Sum();
            }

            // The handler is a caller's.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CaughtAbove(IStep step, int value)
            {
                var node = Make(value);
                try { return Once(step, value) + node.Sum(); }
                catch (InvalidOperationException failure) { return failure.Message.Length * 7 + node.Sum(); }
            }

            // The call decides which way the method goes; only one way uses the object.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Decides(IStep step, int value)
            {
                var node = Make(value);
                if (step.Do(value) % 2 == 0) return value;
                return step.Do(node.Value) + node.Sum();
            }

            // The way out at the start stores nothing, and neither does the first call, so the first one that has to enters the frame:
            // after a class that never collects that is still to be done.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int LeavesEarly(int value)
            {
                if (value % 4 == 3) return value;
                var node = Make(value);
                var result = s_step.Do(value);
                var other = Make(result);
                return Overwrite(result) * 31 + node.Sum() + other.Sum();
            }

            public static int Run(int input)
            {
                var steps = Steps("icaiccaiac");
                var result = 0;
                for (var index = 0; index < steps.Length; index++)
                {
                    var step = steps[index];
                    var next = steps[(index + 1) % steps.Length];
                    s_step = step;
                    result = unchecked(result * 13 + input switch
                    {
                        0 => Once(step, index),
                        1 => Several(step, next, steps[(index + 2) % steps.Length], index),
                        2 => Loop(steps, index),
                        3 => Nested(steps, index),
                        4 => OnTheStack(step, index),
                        5 => InAStruct(step, index),
                        6 => IntoAnArray(step, index),
                        7 => Caught(step, index),
                        8 => CaughtAbove(step, index),
                        9 => Decides(step, index),
                        10 => Caught(Steps("f")[0], index),
                        11 => CaughtAbove(Steps(index % 2 == 0 ? "f" : "i")[0], index),
                        14 => LeavesEarly(index),
                        12 => Loop(Steps(index % 2 == 0 ? "iiaa" : "iiac"), index),
                        _ => Several(steps[0], steps[2], step, index) + Nested(Steps("aic"), 0),
                    });
                }
                return result;
            }
        }
        """;
}
