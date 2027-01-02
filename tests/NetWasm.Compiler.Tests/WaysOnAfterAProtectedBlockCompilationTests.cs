// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Globalization;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// try { await ...; } finally { foreach (...) { } }
// An async method's finally is entered each time the method stops to wait, and then ends at once: such a handler ends in
// two places, and the loop stands between them. The compiler's trace names every method it could only lay out as a dispatcher.
public sealed class WaysOnAfterAProtectedBlockCompilationTests
{
    private const string EntryType = "WaysOnAfterATry.EntryPoint";

    [Theory]
    [InlineData(FinalWasmOptimization.O0, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm64)]
    [InlineData(FinalWasmOptimization.Oz, WasmTarget.Wasm32)]
    public void TheCodeAfterRunsAsOnDesktop(FinalWasmOptimization preset, WasmTarget target)
    {
        var expected = InProcessDesktopResults.Of(Source, "WaysOnAfterATry.Desktop", EntryType);

        using var assets = TestAssets.Create();
        var assembly = assets.CompileSourceWithCompiler($"WaysOnAfterATry{preset}{target}", Source,
            TestAssets.RepositorySdkVersion, "latest", optimize: true, features: ["runtime-async=on"]);
        var trace = Path.Combine(assets.Directory, "compiler.trace");
        var compilation = NetWasmCompiler.Compile(CompilerTestSupport.CreateReactorOptions(
            assets, assembly, EntryType, "Print", target) with
        {
            Optimization = preset,
            DiagnosticTracePath = trace,
        });
        var actual = CompilerTestSupport.ExecuteWithStandardWasiNodeCapturingOutput(
                compilation.ApplicationModule, assets.Directory, 0, target, compilation.StaticDataEnd)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(static line => int.Parse(line, CultureInfo.InvariantCulture))
            .ToArray();

        Assert.Equal(expected, actual);
        string[] refused = [.. File.ReadLines(trace).Where(static line => line.Contains("no layout in place", StringComparison.Ordinal))];
        Assert.Equal([], refused);
    }

    private const string Source = """
        using System;
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;
        using System.Threading;
        using System.Threading.Tasks;

        namespace WaysOnAfterATry;

        public sealed class Pause : INotifyCompletion
        {
            internal static readonly Queue<Action> Waiting = new();
            public bool IsCompleted => false;
            public Pause GetAwaiter() => this;
            public void GetResult() { }
            public void OnCompleted(Action next) => Waiting.Enqueue(next);
        }

        public static class EntryPoint
        {
            private static int s_closed;
            private static int s_left;

            private static readonly Func<List<int>, Task<int>>[] Waiting =
                [CaughtBeforeALoop, CaughtBeforeALoopWithACatch, CaughtInALoopBeforeALoop];

            private static readonly Func<List<int>, int>[] Shapes =
                [LeftPastTheLoop, JoinedOrEnded, JoinedOrEndedInALoop, EndedOrRunOn, EndedOrRunOnInALoop, LoopsLeftBeforeALoop,
                 LeftByACatchPastTheCodeAfter, ReturnedOrTwoThatMeet, ReturnedOrTwoThatMeetInATry,
                 LeftForTheReturnInTheLoopAfter];

            private static readonly List<int>[] Lists = [[], [4, 3], [1, 2, 5, 8], [6, 7, 3, 9, 0], [2, 12, 1], [5]];

            public static int[] Results()
            {
                // Every wait is over once the loop below has run it, with nothing left to another thread.
                SynchronizationContext.SetSynchronizationContext(null);
                var results = new List<int>();
                foreach (var list in Lists)
                {
                    foreach (var shape in Waiting)
                    {
                        (s_closed, s_left) = (0, 3);
                        var task = shape(list);
                        while (Pause.Waiting.TryDequeue(out var next)) next();
                        results.Add(task.IsFaulted ? -1 : task.Result);
                        results.Add(s_closed);
                    }
                    foreach (var shape in Shapes)
                    {
                        (s_closed, s_left) = (0, 3);
                        try { results.Add(shape(list)); }
                        catch (InvalidOperationException) { results.Add(-1); }
                        results.Add(s_closed);
                    }
                }
                return results.ToArray();
            }

            public static int Print(int input)
            {
                foreach (var result in Results()) Console.WriteLine(result);
                return 0;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Risk(int value)
            {
                if (value % 5 == 0) throw new InvalidOperationException();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool Next() => s_left-- > 0;

            private static IEnumerable<int> Own(List<int> list)
            {
                try { foreach (var item in list) yield return item; }
                finally { s_closed++; }
            }

            private static async Task<int> CaughtBeforeALoop(List<int> list)
            {
                var sum = 1;
                try { await new Pause(); Risk(list.Count); }
                catch (InvalidOperationException) { return sum; }
                while (Next()) { sum += 2; }
                return sum + 10;
            }

            private static async Task<int> CaughtBeforeALoopWithACatch(List<int> list)
            {
                var sum = 1;
                try { Risk(list.Count + 2); sum += 2; }
                catch (InvalidOperationException) { await new Pause(); return sum; }
                finally { sum ^= 1; }
                for (var i = 0; i < list.Count; i++)
                {
                    try { Risk(list[i] + 5); sum += list[i]; }
                    catch (InvalidOperationException) { break; }
                    finally { s_closed++; }
                }
                return sum;
            }

            private static async Task<int> CaughtInALoopBeforeALoop(List<int> list)
            {
                var sum = 1;
                foreach (var item in list)
                {
                    try { await new Pause(); Risk(item); }
                    catch (InvalidOperationException) { sum += 100; continue; }
                    while (Next()) { sum += item; }
                    s_left = 2;
                }
                return sum;
            }

            private static int LeftPastTheLoop(List<int> list)
            {
                var (x, sum) = (2, 1);
                while (Next())
                {
                    try { Risk(x + 4); goto After; }
                    catch (InvalidOperationException) { }
                    if (x + sum == 4) goto After;
                    for (var i = 0; i < list.Count; i++)
                    {
                        x = list[i];
                        if (x + sum == 8) goto Inner;
                    }
                    sum += 3;
                Inner:
                    sum ^= 1;
                    x = 1;
                }
                sum += 3;
            After:
                return sum;
            }

            private static int JoinedOrEnded(List<int> list)
            {
                var (x, sum) = (3, 1);
                try
                {
                    foreach (var item in Own(list))
                    {
                        x = item;
                        if (x > 9) goto After;
                        if (x + sum == 6) return sum;
                    }
                    sum += 3;
                After:
                    try { Risk(sum + list.Count); s_closed++; }
                    finally { s_closed += 10; }
                }
                catch (InvalidOperationException) { sum += 50; }
                return sum;
            }

            private static int JoinedOrEndedInALoop(List<int> list)
            {
                var sum = 1;
                foreach (var outer in list)
                {
                    try
                    {
                        foreach (var item in Own(list))
                        {
                            if (item > 9) goto After;
                            if (item + sum == 6) return sum;
                            if (item == outer + 1) goto Last;
                        }
                        sum += 3;
                    After:
                        try { Risk(sum + outer); s_closed++; }
                        finally { s_closed += 10; }
                    Last:
                        try { Risk(sum); }
                        finally { s_closed += 100; }
                    }
                    catch (InvalidOperationException) { sum += 50; }
                }
                return sum;
            }

            private static int EndedOrRunOn(List<int> list)
            {
                var sum = 1;
                try
                {
                    try { Risk(list.Count); if (list.Count > 2) goto Later; }
                    finally { s_closed++; }
                    sum += 3;
                    return sum;
                Later:
                    sum ^= list.Count;
                    try { Risk(sum); }
                    finally { s_closed += 10; }
                }
                catch (InvalidOperationException) { sum += 50; }
                return sum;
            }

            private static int EndedOrRunOnInALoop(List<int> list)
            {
                var sum = 1;
                foreach (var item in list)
                {
                    try { Risk(item + 1); if (item > 1) goto Later; }
                    finally { s_closed++; }
                    sum += 3;
                    return sum;
                Later:
                    sum ^= item;
                    try { Risk(sum + 1); }
                    finally { s_closed += 10; }
                }
                return sum;
            }

            private static int LeftByACatchPastTheCodeAfter(List<int> list)
            {
                var (x, sum) = (0, 1);
                for (var i = 0; i < list.Count; i++)
                {
                    x = list[i];
                    try { for (var j = 0; j < list.Count; j++) { Risk(x + list[j]); } }
                    catch (InvalidOperationException) { goto After; }
                }
                sum += 3;
            After:
                try { Risk(x + 2); }
                catch (InvalidOperationException) { sum += 50; }
                return sum;
            }

            private static int ReturnedOrTwoThatMeet(List<int> list)
            {
                var sum = 1;
                foreach (var item in list)
                {
                    try { Risk(item); if (item > 3) goto Later; if (item == 3) goto Last; }
                    finally { s_closed++; }
                    sum += 3;
                    return sum;
                Later:
                    sum ^= 1;
                    try { Risk(sum + 1); }
                    finally { s_closed += 10; }
                Last:
                    try { Risk(item + 1); }
                    finally { s_closed += 100; }
                }
                return sum;
            }

            private static int LeftForTheReturnInTheLoopAfter(List<int> list)
            {
                var sum = 1;
                for (var i = 0; i < list.Count; i++)
                {
                    try
                    {
                        Risk(list[i]);
                        if (list[i] + sum == 4) return sum;
                        for (var j = 0; j < list.Count; j++) { goto After; }
                    }
                    catch (InvalidOperationException) { if (list[i] > 5) return sum + 2; }
                    sum++;
                }
                sum += 3;
            After:
                foreach (var item in list)
                {
                    if (item + sum == 13) return sum;
                    sum += item;
                }
                return sum;
            }

            private static int ReturnedOrTwoThatMeetInATry(List<int> list)
            {
                var (x, sum) = (0, 1);
                do
                {
                    try
                    {
                        try { Risk(x + 1); if (x > 1) goto Later; }
                        catch (InvalidOperationException) { goto Last; }
                        if (list.Count == x) return sum;
                    Later:
                        try { Risk(x + 3); sum += 2; }
                        catch (InvalidOperationException) { sum += 50; }
                    Last:
                        try { Risk(sum + x); }
                        catch (InvalidOperationException) { sum += 100; }
                    }
                    catch (ArgumentException) { sum = 0; }
                    x++;
                }
                while (x < list.Count);
                return sum;
            }

            private static int LoopsLeftBeforeALoop(List<int> list)
            {
                var (x, sum) = (3, 1);
                foreach (var outer in list)
                {
                    foreach (var item in Own(list))
                    {
                        if (item + sum == 7) return sum;
                        x += item;
                        goto After;
                    }
                    sum += 3;
                After:
                    sum ^= x;
                }
                while (Next()) { sum++; }
                return sum;
            }
        }
        """;
}
