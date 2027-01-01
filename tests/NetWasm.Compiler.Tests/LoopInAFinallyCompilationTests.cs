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
public sealed class LoopInAFinallyCompilationTests
{
    private const string EntryType = "LoopInAFinally.EntryPoint";

    [Theory]
    [InlineData(FinalWasmOptimization.O0, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm64)]
    [InlineData(FinalWasmOptimization.Oz, WasmTarget.Wasm32)]
    public void EveryFinallyRunsAsOnDesktop(FinalWasmOptimization preset, WasmTarget target)
    {
        var expected = InProcessDesktopResults.Of(Source, "LoopInAFinally.Desktop", EntryType);

        using var assets = TestAssets.Create();
        var assembly = assets.CompileSourceWithCompiler($"LoopInAFinally{preset}{target}", Source,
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
        Assert.DoesNotContain("no layout in place", File.ReadAllText(trace), StringComparison.Ordinal);
    }

    private const string Source = """
        using System;
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;
        using System.Threading;
        using System.Threading.Tasks;

        namespace LoopInAFinally;

        public sealed class Pause : INotifyCompletion
        {
            internal static readonly Queue<Action> Waiting = new();
            public bool IsCompleted => false;
            public Pause GetAwaiter() => this;
            public void GetResult() { }
            public void OnCompleted(Action next) => Waiting.Enqueue(next);
        }

        public sealed class Closer(List<int> list) : IAsyncDisposable
        {
            public async ValueTask DisposeAsync()
            {
                try { await new Pause(); }
                finally { foreach (var item in list) EntryPoint.Closed += item; EntryPoint.Closed ^= 9; }
            }
        }

        public sealed class Part(int value) : IDisposable
        {
            internal int Value { get; } = value;
            public void Dispose() => EntryPoint.Closed = EntryPoint.Closed * 3 + Value;
        }

        public static class EntryPoint
        {
            internal static int Closed;

            private static readonly Func<List<int>, Task<int>>[] Shapes =
            [
                Alone, InALoop, LeftEarly, AfterACatch, Nested, InAnArm, EndsInTheLoop, NotAsync, AsyncUsing, AsyncUsingAlone,
                AsyncIterator, Drained, AwaitsInItsLoop, AwaitsInALoopOfALoop,
            ];

            private static readonly List<int>[] Lists = [[], [4, 3], [1, 2, 5, 8], [6, 7, 3, 9, 0]];

            public static int[] Results()
            {
                // Every wait is over once the loop below has run it, with nothing left to another thread.
                SynchronizationContext.SetSynchronizationContext(null);
                var results = new List<int>();
                foreach (var shape in Shapes)
                {
                    foreach (var list in Lists)
                    {
                        Closed = 0;
                        var task = shape(list);
                        while (Pause.Waiting.TryDequeue(out var next)) next();
                        results.Add(task.IsFaulted ? -1 : task.Result);
                        results.Add(Closed);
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

            private static async Task<int> Alone(List<int> list)
            {
                var sum = 1;
                try { await new Pause(); Risk(list.Count + 1); sum++; }
                finally { foreach (var item in list) Closed += item; }
                return sum;
            }

            private static async Task<int> InALoop(List<int> list)
            {
                var sum = 1;
                foreach (var outer in list)
                {
                    try { await new Pause(); Risk(outer); sum += outer; }
                    finally { foreach (var item in list) Closed += item; Closed ^= 3; }
                }
                return sum;
            }

            private static async Task<int> LeftEarly(List<int> list)
            {
                var sum = 1;
                foreach (var outer in list)
                {
                    try
                    {
                        if (outer == 5) return sum;
                        if (outer == 3) goto Found;
                        await new Pause();
                        sum += outer;
                    }
                    finally { foreach (var item in list) Closed += item; Closed ^= 3; }
                }
                sum += 100;
            Found:
                return sum;
            }

            private static async Task<int> AfterACatch(List<int> list)
            {
                var sum = 1;
                try { await new Pause(); Risk(list.Count + 1); }
                catch (InvalidOperationException) { sum += 10; await new Pause(); }
                finally { foreach (var item in list) { Closed += item; if (item == 7) Closed++; } }
                return sum;
            }

            private static async Task<int> Nested(List<int> list)
            {
                var sum = 1;
                try
                {
                    try { await new Pause(); sum += list.Count; }
                    finally { foreach (var item in list) Closed += item; }
                    await new Pause();
                    Risk(sum);
                }
                finally
                {
                    try { Risk(list.Count + 1); }
                    catch (InvalidOperationException) { Closed += 1000; }
                    foreach (var item in list) Closed ^= item;
                }
                return sum;
            }

            private static async Task<int> InAnArm(List<int> list)
            {
                var sum = 1;
                try { await new Pause(); sum += list.Count; }
                finally
                {
                    if (list.Count > 2) { foreach (var item in list) Closed += item; }
                    else { Closed = 5; }
                }
                return sum;
            }

            private static async Task<int> EndsInTheLoop(List<int> list)
            {
                var sum = 1;
                try { await new Pause(); sum += list.Count; }
                finally
                {
                    for (var index = 0; ; index++)
                    {
                        if (index >= list.Count) goto Done;
                        Closed += list[index];
                    }
                Done:;
                }
                return sum;
            }

            private static async Task<int> AsyncUsing(List<int> list)
            {
                var sum = 1;
                try
                {
                    await using var closer = new Closer(list);
                    foreach (var item in list) { await new Pause(); Risk(item); sum += item; }
                }
                catch (InvalidOperationException) { foreach (var item in list) sum += item; await new Pause(); }
                finally { foreach (var item in list) Closed += item; Closed ^= 3; }
                return sum;
            }

            private static async Task<int> AsyncUsingAlone(List<int> list)
            {
                var sum = 1;
                foreach (var outer in list)
                {
                    await using (new Closer(list)) { foreach (var item in list) { if (item == 9) break; sum += item; } }
                }
                return sum;
            }

            private static async IAsyncEnumerable<int> Items(List<int> list)
            {
                try
                {
                    foreach (var item in list) { await new Pause(); Risk(item); yield return item; }
                }
                finally { foreach (var item in list) Closed += item; Closed ^= 5; await new Pause(); }
            }

            private static async Task<int> AsyncIterator(List<int> list)
            {
                var sum = 1;
                try { await foreach (var item in Items(list)) { if (item == 3) break; sum += item; } }
                catch (InvalidOperationException) { sum += 10; }
                finally { foreach (var item in list) Closed += item; Closed ^= 3; }
                return sum;
            }

            private static async Task<int> Drained(List<int> list)
            {
                using var whole = new Part(50);
                var sum = 1;
                var parts = new Stack<Part>();
                parts.Push(new Part(1));
                try
                {
                    while (parts.TryPeek(out var part))
                    {
                        sum += part.Value;
                        if (sum % 3 == 0) await new Pause();
                        if (parts.Count <= list.Count) { parts.Push(new Part(list[parts.Count - 1])); Risk(sum); }
                        else if (sum % 2 == 0) { parts.Pop().Dispose(); sum++; }
                        else break;
                    }
                    if (sum > 5) await new Pause();
                }
                finally
                {
                    while (parts.TryPop(out var part)) part.Dispose();
                }
                return sum;
            }

            private static async Task<int> AwaitsInItsLoop(List<int> list)
            {
                var sum = 1;
                var left = new Stack<int>(list);
                try { await new Pause(); Risk(list.Count + 1); sum += list.Count; }
                finally
                {
                    while (left.TryPop(out var item))
                    {
                        await new Pause();
                        if (item == 2) continue;
                        Closed = Closed * 3 + item;
                        if (item == 7) break;
                    }
                }
                return sum;
            }

            private static async Task<int> AwaitsInALoopOfALoop(List<int> list)
            {
                var sum = 1;
                foreach (var outer in list)
                {
                    try { if (outer == 9) break; await new Pause(); sum += outer; }
                    finally
                    {
                        foreach (var item in list)
                        {
                            try { Risk(item); await new Pause(); Closed += item; }
                            catch (InvalidOperationException) { Closed ^= 3; }
                            finally { while (Closed > 100) Closed -= 7; }
                        }
                    }
                }
                return sum;
            }

            private static Task<int> NotAsync(List<int> list)
            {
                var sum = 1;
                foreach (var outer in list)
                {
                    try { if (outer == 9) return Task.FromResult(sum); sum += outer; }
                    finally { foreach (var item in list) Closed += item; Closed ^= 3; }
                }
                return Task.FromResult(sum);
            }
        }
        """;
}
