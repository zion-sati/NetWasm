// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// A local or argument a null test or an earlier access found non-null skips the null checks of its later accesses
// (CheckedSlotNullCheckPlanner), and every way it can become null again keeps them: a store in a loop or a branch the
// test's block dominates, a store in a finally (one the optimizer copies onto the leave's path and one holding a try,
// which it does not) or a catch the code goes on from, a store through a ref to it, a join with a path the test does not
// cover. Field, array, string, delegate and callvirt accesses, `is T t`, `?.` and a
// string switch, at every level, as desktop .NET runs them.
public sealed class CheckedSlotNullCheckCompilationTests(CorrectnessTestRunner runner)
{
    public static TheoryData<FinalWasmOptimization> Levels =>
    [
        FinalWasmOptimization.O0, FinalWasmOptimization.O1, FinalWasmOptimization.Oz, FinalWasmOptimization.O3,
    ];

    [Theory]
    [MemberData(nameof(Levels))]
    public void NullTestedSlotsThrowExactlyAsDesktopDoes(FinalWasmOptimization optimization) =>
        runner.Run(new("CheckedSlotNullCheck" + optimization, "CheckedSlotNullCheck", Source, [.. Enumerable.Range(0, 48)])
        {
            ReportAllMismatches = true,
            Optimization = optimization,
            ExecuteOptimizedWasm = optimization is not (FinalWasmOptimization.None or FinalWasmOptimization.O0),
        });

    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;
        namespace CheckedSlotNullCheck;

        public sealed class Node
        {
            public int Value;
            public Node? Next;

            public Node(int value, Node? next = null)
            {
                Value = value;
                Next = next;
            }

            public int Twice() => Value * 2;
        }

        public static class EntryPoint
        {
            public static int RunDesktop(int input) => Run(input);
            public static int Trace() => 0;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Tested(Node? n) => n != null ? n.Value : -1;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Dominated(Node? n)
            {
                if (n is null) return -1;
                var first = n.Value;
                return first > 0 ? n.Value + n.Twice() : n.Value - 1;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Walk(Node? n)
            {
                var total = 0;
                while (n != null)
                {
                    total += n.Value;
                    n = n.Next;
                }
                return total;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int StoredUnderTheTest(Node? n, bool reset)
            {
                if (n != null)
                {
                    if (reset) n = null;
                    return n!.Value;
                }
                return -1;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int StoredInAFinally(Node? n)
            {
                _ = n!.Value;
                try
                {
                    n.Value++;
                }
                finally
                {
                    n = null;
                }
                return n!.Value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Node? Nothing(bool raise) => raise ? throw new InvalidOperationException() : null;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int StoredInAFinallyWithATry(Node? n, bool raise)
            {
                _ = n!.Value;
                try
                {
                    n.Value++;
                }
                finally
                {
                    try
                    {
                        n = Nothing(raise);
                    }
                    catch (InvalidOperationException)
                    {
                        n = null;
                    }
                }
                return n!.Value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int StoredInACatch(Node? n, bool raise)
            {
                if (n == null) return -1;
                try
                {
                    if (raise) throw new InvalidOperationException();
                }
                catch (InvalidOperationException)
                {
                    n = null;
                }
                return n!.Value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Pattern(object? o) => o is Node node ? node.Value + node.Twice() : -3;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Text(string? s) => s is not null && s.Length == 3 ? s[0] + s.Length : -4;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Call(Func<int>? f) => f != null ? f() + f() : -5;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Elements(int[]? a) => a != null ? a.Length + a[0] : -6;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Joined(Node? n, bool first)
            {
                var result = 0;
                if (first) result = n!.Value;
                return result + n!.Value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Copied(Node? n)
            {
                var m = n;
                if (m == null) return -7;
                return m.Next == null ? m.Value : m.Next.Value + m.Value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int EitherPath(Node? n)
            {
                Node? x = null;
                if (n != null) x = n;
                return x!.Value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int StoredInALoop(Node? n, int count)
            {
                if (n == null) return -8;
                for (var i = 0; i < count; i++)
                {
                    n!.Value += i;
                    if (i == 2) n = n.Next;
                }
                return n?.Value ?? -9;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Elementwise(Node?[] nodes)
            {
                var sum = 0;
                foreach (var node in nodes) sum += node != null ? node.Value : 100;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ThroughARef(Node? n, bool reset)
            {
                ref var held = ref n;
                if (n != null)
                {
                    if (reset) held = null;
                    return n!.Value;
                }
                return -10;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Assigned(Node? n)
            {
                Node? next;
                if ((next = n?.Next) != null) return next.Value;
                return -11;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Switched(string? s) => s switch
            {
                "alpha" => 1, "beta" => 2, "gamma" => 3, "delta" => 4, "epsilon" => 5, "zeta" => 6, "eta" => 7,
                _ => s?.Length ?? -12,
            };

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Compared(Node? n) => (object?)n != null && ReferenceEquals(n.Next, null) ? n.Value : -13;

            public static int Run(int input)
            {
                var chain = new Node(1, new Node(2, new Node(3)));
                try
                {
                    return input switch
                    {
                        0 => Tested(null),
                        1 => Tested(new Node(4)),
                        2 => Dominated(null),
                        3 => Dominated(new Node(5)),
                        4 => Dominated(new Node(-5)),
                        5 => Walk(chain),
                        6 => Walk(null),
                        7 => StoredUnderTheTest(new Node(6), true),
                        8 => StoredUnderTheTest(new Node(6), false),
                        9 => StoredUnderTheTest(null, true),
                        10 => StoredInAFinally(new Node(7)),
                        11 => StoredInAFinally(null),
                        12 => StoredInACatch(new Node(8), true),
                        13 => StoredInACatch(new Node(8), false),
                        14 => Pattern(new Node(9)),
                        15 => Pattern("node"),
                        16 => Pattern(null),
                        17 => Text("abc"),
                        18 => Text("ab"),
                        19 => Text(null),
                        20 => Call(() => 7),
                        21 => Call(null),
                        22 => Elements([4]),
                        23 => Elements([]),
                        24 => Elements(null),
                        25 => Joined(null, true),
                        26 => Joined(null, false),
                        27 => Joined(new Node(10), false),
                        28 => Copied(chain),
                        29 => Copied(new Node(11)),
                        30 => Copied(null),
                        31 => EitherPath(new Node(12)),
                        32 => EitherPath(null),
                        33 => StoredInALoop(chain, 5),
                        34 => StoredInALoop(new Node(13), 5),
                        35 => StoredInALoop(null, 3),
                        36 => Elementwise([new Node(1), null, new Node(2)]),
                        37 => ThroughARef(new Node(14), true),
                        38 => ThroughARef(new Node(14), false),
                        39 => Assigned(chain),
                        40 => Assigned(new Node(15)),
                        41 => Switched("delta"),
                        42 => Switched("other"),
                        43 => Switched(null),
                        44 => Compared(new Node(16)),
                        45 => Compared(null),
                        46 => StoredInAFinallyWithATry(new Node(17), false),
                        _ => StoredInAFinallyWithATry(new Node(18), true),
                    };
                }
                catch (NullReferenceException) { return -1000; }
                catch (IndexOutOfRangeException) { return -2000; }
            }
        }
        """;
}
