// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// Branches out of nested loops to an enclosing loop's exit, compiled in process: structuring branches to a label after
// the enclosing loop instead of ending the inner loop's arm, which fell into the inner loop's continue. The shapes are
// two and three loops deep, from a switch arm, inside a try, a break after the inner loop, an inner loop that leaves
// only by the exit, and jumps to an enclosing loop's continue (its increment, its header, a do-while's body). Each inner loop counts its iterations, so a missed exit returns -1 instead of
// running forever.
public sealed class NestedLoopExitCompilationTests
{
    private const string EntryType = "NestedLoopExit.EntryPoint";

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void EveryExitReachesItsTargetAsOnDesktop(WasmTarget target)
    {
        var expected = InProcessDesktopResults.Of(Source, "NestedLoopExit.Desktop", EntryType);

        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource($"NestedLoopExit{target}", Source);
        var compilation = NetWasmCompiler.Compile(CompilerTestSupport.CreateReactorOptions(
            assets, assembly, EntryType, "Print", target));
        var actual = CompilerTestSupport.ExecuteWithStandardWasiNodeCapturingOutput(
                compilation.ApplicationModule, assets.Directory, 0, target, compilation.StaticDataEnd)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(int.Parse)
            .ToArray();

        Assert.Equal(expected, actual);
    }

    private const string Source = """
        using System;

        namespace NestedLoopExit;

        public static class EntryPoint
        {
            private const int Budget = 10_000;
            private static int _guard;

            private static readonly Func<int, int>[] Shapes =
                [TwoDeep, ThreeDeep, Switched, Protected, SharedExit, ContinueOuter, ContinueOuterHeader, ContinueOuterDoWhile, BreakAfterInner, InnerOnlyExit];

            public static int[] Results()
            {
                var results = new int[Shapes.Length * 24];
                for (var shape = 0; shape < Shapes.Length; shape++)
                {
                    for (var value = 0; value < 24; value++)
                    {
                        results[shape * 24 + value] = Shapes[shape](value * 3);
                    }
                }
                return results;
            }

            public static int Print(int input)
            {
                foreach (var result in Results()) Console.WriteLine(result);
                return input;
            }

            private static bool Spent() => ++_guard > Budget;

            private static int TwoDeep(int value)
            {
                _guard = 0;
                var total = 0;
                for (var i = 0; i < 5; i++)
                {
                    for (var j = 0; j < 5; j++)
                    {
                        if (Spent()) return -1;
                        if (i * 5 + j == value % 27) goto Exit;
                        total += i ^ j;
                    }
                    total += 2;
                }
            Exit:
                return total;
            }

            private static int ThreeDeep(int value)
            {
                _guard = 0;
                var total = 0;
                var i = 0;
                while (i < 4)
                {
                    var j = 0;
                    while (j < 4)
                    {
                        var k = 0;
                        while (k < 4)
                        {
                            if (Spent()) return -1;
                            if (i * 16 + j * 4 + k == value % 70) goto Exit;
                            total += i + j * k;
                            k++;
                        }
                        j++;
                    }
                    i++;
                }
            Exit:
                return total * 3 + i;
            }

            private static int Switched(int value)
            {
                _guard = 0;
                var total = 0;
                var i = 0;
                while (i < 6)
                {
                    var j = 0;
                    while (j < 4)
                    {
                        if (Spent()) return -1;
                        if (i * 4 + j == value % 29) goto Exit;
                        total += j;
                        j++;
                    }
                    switch ((i + value) % 4)
                    {
                        case 0:
                            total += 3;
                            break;
                        case 1:
                            total -= 1;
                            break;
                        case 2:
                            if (value % 3 == 0) goto Exit;
                            total += 5;
                            break;
                        default:
                            total *= 2;
                            break;
                    }
                    i++;
                }
            Exit:
                return total * 11 + i;
            }

            private static int Protected(int value)
            {
                _guard = 0;
                var total = 0;
                var i = 0;
                try
                {
                    while (i < 4)
                    {
                        var j = 0;
                        while (j < 4)
                        {
                            if (Spent()) return -1;
                            if (i * 4 + j == value % 19) goto Exit;
                            if (j == value % 7 + 3) throw new InvalidOperationException();
                            total += j;
                            j++;
                        }
                        i++;
                    }
                Exit:
                    total += 200;
                }
                catch (InvalidOperationException)
                {
                    total += 1000;
                }
                finally
                {
                    total += 10;
                }
                return total * 13 + i;
            }

            private static int SharedExit(int value)
            {
                _guard = 0;
                var total = 0;
                var i = 0;
            Head:
                while (i < 5)
                {
                    var j = 0;
                    while (true)
                    {
                        if (Spent()) return -1;
                        if (j >= 5) goto Exit;
                        if (j == value % 7) { i++; goto Head; }
                        total += j;
                        j++;
                    }
                }
            Exit:
                return total * 3 + i;
            }

            private static int BreakAfterInner(int value)
            {
                _guard = 0;
                var total = 0;
                var i = 0;
                while (i < 6)
                {
                    i++;
                    if (i % 3 == value % 3) continue;
                    var j = 0;
                    while (j < 5)
                    {
                        if (Spent()) return -1;
                        if (j == value % 11) goto Exit;
                        total += j;
                        j++;
                    }
                    break;
                }
            Exit:
                return total * 3 + i;
            }

            private static int InnerOnlyExit(int value)
            {
                _guard = 0;
                var total = 0;
                var i = 0;
                while (true)
                {
                    i++;
                    if (Spent()) return -1;
                    if (i % 4 == value % 4) continue;
                    while (true)
                    {
                        if (Spent()) return -1;
                        if (total > value) goto Exit;
                        total += i;
                        if (total % 5 == 0) break;
                    }
                    if (i > 20) goto Exit;
                }
            Exit:
                return total * 3 + i;
            }

            private static int ContinueOuterHeader(int value)
            {
                _guard = 0;
                var total = 0;
                var i = 0;
            Head:
                while (i < 5)
                {
                    i++;
                    var j = 0;
                    while (j < 5)
                    {
                        if (Spent()) return -1;
                        if ((i * 5 + j) % 6 == value % 6) goto Head;
                        total += j;
                        j++;
                    }
                    total += 100;
                }
                return total * 3 + i;
            }

            private static int ContinueOuterDoWhile(int value)
            {
                _guard = 0;
                var total = 0;
                var i = 0;
                do
                {
                    var j = 0;
                    do
                    {
                        if (Spent()) return -1;
                        if ((i * 4 + j) % 5 == value % 5) goto Next;
                        total += j;
                        j++;
                    }
                    while (j < 4);
                    total += 100;
                Next:
                    i++;
                }
                while (i < 4);
                return total;
            }

            private static int ContinueOuter(int value)
            {
                _guard = 0;
                var total = 0;
                for (var i = 0; i < 4; i++)
                {
                    for (var j = 0; j < 4; j++)
                    {
                        for (var k = 0; k < 4; k++)
                        {
                            if (Spent()) return -1;
                            if ((i * 16 + j * 4 + k) % 9 == value % 9) goto Next;
                            total += k;
                        }
                        total += 10;
                    }
                    total += 100;
                Next:;
                }
                return total;
            }
        }
        """;
}
