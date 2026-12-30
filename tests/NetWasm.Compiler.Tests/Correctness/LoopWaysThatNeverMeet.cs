// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Globalization;
using System.Text.RegularExpressions;

namespace NetWasm.Compiler.Tests.Correctness;

// C# methods of several statements in a row, each a loop (or a switch, or a loop entered in the middle) left by ways that
// never all meet, one of them often a throw, in one arm of an if whose other arm has a protected block. A form is how the
// loop is left; N in it is the statement's number.
internal static partial class LoopWaysThatNeverMeet
{
    private static readonly Dictionary<string, string> InAnArm = new(StringComparer.Ordinal)
    {
        ["Break"] = "foreach (var x in list) { if (x == N) break; sum += x; }",
        ["Return"] = "foreach (var x in list) { if (x == N) break; if (x == 90) return sum; sum += x; }",
        ["Goto"] = "foreach (var x in list) { if (x == N) goto afterN; sum += x; } sum += 3; afterN: sum ^= N;",
        ["Throw"] = "foreach (var x in list) { if (x == N) break; if (x == 90) throw new FormatException(); sum += x; }",
        ["Using"] = """
            foreach (var x in list)
            {
                using var held = new Held();
                if (x == N) break;
                if (x == 90) continue;
                sum += x;
            }
            """,
        ["Nested"] = """
            foreach (var x in list)
            {
                try
                {
                    try { if (x == N) break; sum++; }
                    finally { Closed++; }
                    if (x == 90) goto afterN;
                }
                finally { Closed++; }
                sum += x;
            }
            sum += 2;
            afterN: sum ^= N;
            """,
        ["Catch"] = """
            foreach (var x in list)
            {
                try { Risk(x + N); sum += x; }
                catch (InvalidOperationException) { if (x == N) break; sum++; }
                catch (ArgumentException) { sum += 2; break; }
            }
            """,
        ["Loops"] = """
            foreach (var x in list)
            {
                foreach (var y in list) { if (y == N) break; if (x + y == N + 11) goto afterN; sum += y; }
            }
            afterN: sum++;
            """,
        ["Awaited"] = """
            await foreach (var x in Later(list))
            {
                if (x == N) break;
                if (x == 90) throw new FormatException();
                sum += x;
            }
            """,
    };

    private static readonly Dictionary<string, string> Whole = new(StringComparer.Ordinal)
    {
        ["Switch"] = """
            if (numbers.Length == N)
            {
                try
                {
                    switch (sum & 3)
                    {
                        case 0: sum += N; goto firstN;
                        case 1: sum -= N; goto secondN;
                        case 2: throw new InvalidOperationException();
                    }
                    sum++;
                }
                finally { Closed++; }
                sum += 2;
                firstN: sum += 5;
                secondN: sum ^= 7;
            }
            else { try { sum++; Risk(sum); } finally { Closed++; } }
            """,
        ["AfterAFinally"] = """
            for (var passN = 0; passN < 2; passN++)
            {
                try { sum += N; }
                finally { do { Closed++; } while (Closed % 3 != 0); }
                do
                {
                    try { if (++Closed % 4 == 1) throw new InvalidOperationException(); sum += 100; }
                    catch (InvalidOperationException) { sum += 3; }
                }
                while (++Closed % 5 != 0);
            }
            """,
        ["Entered"] = """
            if (sum != N)
            {
                var i = N & 1;
                goto testN;
                bodyN:
                if (i == 5) goto thirdN;
                if (numbers.Length > i && numbers[i] == N) goto doneN;
                sum += i;
                i++;
                testN:
                if (sum < 1000) goto bodyN;
                throw new FormatException();
                thirdN: sum++;
                doneN: ;
            }
            else { try { Closed++; Risk(sum); } finally { Closed++; } }
            """,
    };

    private const string Arm = """
        if (numbers.Length == N)
        {
            if (list.Count != 0)
            {
        LOOP
            }
            else { try { sum++; Risk(sum); } finally { Closed++; } }
        }
        else { foreach (var x in source) { if (x == N) break; sum += x; } }
        """;

    internal static IReadOnlyList<string> Forms { get; } = [.. InAnArm.Keys, .. Whole.Keys];

    internal static string Methods(int statements) => string.Join('\n', Forms.Select(form => Method(form, statements)));

    internal static string Method(string form, int statements)
    {
        var statement = Whole.TryGetValue(form, out var whole) ? whole : Arm.Replace("LOOP", InAnArm[form], StringComparison.Ordinal);
        var numbered = Enumerable.Range(0, statements)
            .Select(number => NumberInName().Replace(statement, number.ToString(CultureInfo.InvariantCulture)));
        var result = form == "Awaited" ? "async Task<int>" : "int";
        return $$"""
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static {{result}} {{form}}(List<int> list, int[] numbers, IEnumerable<int> source, int sum)
            {
            {{string.Join('\n', numbered)}}
                return sum;
            }
            """;
    }

    internal const string Usings = """
        using System;
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;
        using System.Threading.Tasks;
        """;

    // What the methods call.
    internal const string Members = """
        internal static int Closed;

        private sealed class Held : IDisposable
        {
            public void Dispose() => Closed++;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Risk(int value)
        {
            if (value % 5 == 0) throw new InvalidOperationException();
            if (value % 7 == 0) throw new ArgumentException("seven");
        }

        private static IEnumerable<int> Own(int first)
        {
            try { yield return first; yield return 9; yield return 2; }
            finally { Closed++; }
        }

        private static async IAsyncEnumerable<int> Later(List<int> list)
        {
            foreach (var x in list) { await new Pause(); yield return x; }
        }

        // Never complete when it is awaited: what follows runs from Finish.
        private sealed class Pause : INotifyCompletion
        {
            internal static readonly Queue<Action> Waiting = new();
            public bool IsCompleted => false;
            public Pause GetAwaiter() => this;
            public void GetResult() { }
            public void OnCompleted(Action continuation) => Waiting.Enqueue(continuation);
        }

        private static int Finish(Task<int> task)
        {
            while (Pause.Waiting.TryDequeue(out var next)) next();
            return task.GetAwaiter().GetResult();
        }
        """;

    // N on its own or at the end of a label's name.
    [GeneratedRegex(@"N\b")]
    private static partial Regex NumberInName();
}
