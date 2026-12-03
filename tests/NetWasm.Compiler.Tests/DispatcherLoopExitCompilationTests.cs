// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// An inner loop whose body is a dispatcher, as two unsigned checks sharing one throw make it (`a || b`; an inlined
// Span<T>.Slice's bounds checks in ImageSharp's PngDecoderCore.DecodePixelData at O3), with a goto out of enclosing
// loops. The dispatcher's exit to the code after an enclosing loop fell into the inner loop's continue, so the method
// went on looping; the build failed on it (NW1011) once the edge validator checked every edge: Rows at O0 in Release,
// ThreeDeep and DispatcherAfterTry at O0 and in Release at every level. A miss counts on instead of leaving, so it
// returns a wrong value. The shapes with a try (a leave target whose code leaves both loops, a dispatcher in a try, a
// catch that leaves both loops) are the controls: exception regions are emitted apart, and leave through their
// continuations. The checks read static fields so no level folds them away, and they never throw. The program answers
// as on desktop.
public sealed class DispatcherLoopExitCompilationTests
{
    public static TheoryData<bool, FinalWasmOptimization> Cases()
    {
        var cases = new TheoryData<bool, FinalWasmOptimization>();
        foreach (var optimization in new[]
            { FinalWasmOptimization.None, FinalWasmOptimization.O1, FinalWasmOptimization.O3, FinalWasmOptimization.Oz })
        {
            cases.Add(false, optimization);
            cases.Add(true, optimization);
        }
        return cases;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void AGotoOutOfALoopWhoseBodyIsADispatcherLeavesBothLoops(bool optimize, FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        ICompilationScenarioExecutor executor = new CompilationScenarioExecutor(assets);
        var name = $"DispatcherLoopExit{optimization}{(optimize ? "Release" : "Debug")}";

        var result = executor.Execute(new CompilationScenario(
            name,
            Source,
            "DispatcherLoopExit.EntryPoint",
            optimize,
            WasmTarget.Wasm32,
            41,
            [])
        {
            Optimization = optimization,
        });

        Assert.Equal(Assert.Single(InProcessDesktopResults.Of(Source, name + "Desktop", "DispatcherLoopExit.EntryPoint")), result);
    }

    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;
        namespace DispatcherLoopExit;

        public static class EntryPoint
        {
            private static int _width = 8;
            private static int _limit = 1000;

            [MethodImpl(MethodImplOptions.NoInlining)]
            static int Read(int value, int row, int column) => (value + row * 4 + column) % 9 - 1;

            [MethodImpl(MethodImplOptions.NoInlining)]
            static int Rows(int value)
            {
                var total = 0;
                var i = 0;
                for (; i < 6; i++)
                {
                    for (var j = 0; j < 4; j++)
                    {
                        if ((uint)j > (uint)_width || (uint)(_limit - j) > 1000u)
                            throw new InvalidOperationException();
                        var read = Read(value, i, j);
                        if (read <= 0) goto End;
                        total += read * (j + 1);
                    }
                    total++;
                }
            End:
                return total * 7 + i;
            }

            // The same with the loops' tests at their tops and the exit after more code.
            [MethodImpl(MethodImplOptions.NoInlining)]
            static int Columns(int value)
            {
                var total = 0;
                var i = 0;
                while (i < 5)
                {
                    var j = 0;
                    while (j < 3)
                    {
                        if ((uint)i > (uint)_width || (uint)(_limit - i) > 1000u)
                            throw new InvalidOperationException();
                        if (Read(value, j, i) <= 0) goto Done;
                        total += i * 3 + j;
                        j++;
                    }
                    i++;
                }
                total *= 5;
            Done:
                return total * 11 + i;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            static void Maybe(int value) { if (value == 5) throw new InvalidOperationException(); }

            // A try's leave target whose code leaves both loops.
            [MethodImpl(MethodImplOptions.NoInlining)]
            static int ContinuationLeaves(int value)
            {
                var total = 0;
                var i = 0;
                for (; i < 6; i++)
                {
                    for (var j = 0; j < 4; j++)
                    {
                        try
                        {
                            Maybe(Read(value, i, j));
                            if (Read(value, i, j) <= 1) goto Early;
                            total += j;
                        }
                        catch (InvalidOperationException) { total += 100; }
                        continue;
                    Early:
                        if (Read(value, j, i) < 4) goto End;
                        total += 2;
                    }
                    total++;
                }
            End:
                return total * 7 + i;
            }

            // A dispatcher inside a try in nested loops, with a goto out of every loop.
            [MethodImpl(MethodImplOptions.NoInlining)]
            static int DispatcherInTry(int value)
            {
                var total = 0;
                var i = 0;
                for (; i < 6; i++)
                {
                    for (var j = 0; j < 4; j++)
                    {
                        try
                        {
                            if ((uint)j > (uint)_width || (uint)(_limit - j) > 1000u)
                                throw new ArgumentException();
                            if (Read(value, i, j) <= 0) goto End;
                            total += j;
                        }
                        finally { total += 3; }
                    }
                    total++;
                }
            End:
                return total * 7 + i;
            }

            // A catch handler that leaves both loops, after a dispatcher in the loop body.
            [MethodImpl(MethodImplOptions.NoInlining)]
            static int HandlerLeaves(int value)
            {
                var total = 0;
                var i = 0;
                for (; i < 6; i++)
                {
                    for (var j = 0; j < 4; j++)
                    {
                        if ((uint)j > (uint)_width || (uint)(_limit - j) > 1000u)
                            throw new ArgumentException();
                        try { Maybe(Read(value, i, j) + 4); total += j; }
                        catch (InvalidOperationException) { if (Read(value, j, i) < 5) goto End; total += 50; }
                    }
                    total++;
                }
            End:
                return total * 7 + i;
            }

            // A dispatcher in a loop body after a try whose leave target is past both loops.
            [MethodImpl(MethodImplOptions.NoInlining)]
            static int DispatcherAfterTry(int value)
            {
                var total = 0;
                var i = 0;
                for (; i < 6; i++)
                {
                    var j = 0;
                    while (j < 4)
                    {
                        try { if (Read(value, i, j) == 6) goto End; }
                        catch (InvalidOperationException) { total--; }
                        if ((uint)j > (uint)_width || (uint)(_limit - j) > 1000u)
                            throw new ArgumentException();
                        if (Read(value, j, i) <= 0) break;
                        if (Read(value, i, i) == 7) goto End;
                        total += j;
                        j++;
                    }
                    total++;
                }
            End:
                return total * 7 + i;
            }

            // Three loops deep, a dispatcher in the innermost, exits to the middle and outer loops' exits.
            [MethodImpl(MethodImplOptions.NoInlining)]
            static int ThreeDeep(int value)
            {
                var total = 0;
                var i = 0;
                for (; i < 4; i++)
                {
                    var j = 0;
                    for (; j < 4; j++)
                    {
                        for (var k = 0; k < 3; k++)
                        {
                            if ((uint)k > (uint)_width || (uint)(_limit - k) > 1000u)
                                throw new ArgumentException();
                            var read = Read(value, i + j, k);
                            if (read <= 0) goto End;
                            if (read == 6) goto NextOuter;
                            total += read;
                        }
                    }
                NextOuter:
                    total += j;
                }
            End:
                return total * 7 + i;
            }

            public static int Run(int input)
            {
                var result = 17;
                for (var value = input; value < input + 12; value++)
                    result = unchecked(result * 31 + Rows(value) * 7 + Columns(value) * 13 + ContinuationLeaves(value) * 3 +
                        DispatcherInTry(value) * 5 + HandlerLeaves(value) * 7 + DispatcherAfterTry(value) * 11 + ThreeDeep(value));
                return result;
            }

            public static int[] Results() => new[] { Run(41) };
        }
        """;
}
