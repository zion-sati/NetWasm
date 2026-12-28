// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// A loop the optimizer copies keeps its lines: the frame of a call that throws inside a span loop's versioned copy
// (O1 and O3) and inside a constant trip loop's unrolled copies (O3) names the line of the call, as at O0, where neither
// copy is made. A copy is spliced in for the loop's entry branch and reported that branch's line until each copied
// instruction kept its own.
public sealed class LoopCopyFrameCompilationTests
{
    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Check(int value) => value == 7 ? throw new InvalidOperationException("seven") : value;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Versioned(ReadOnlySpan<int> values)
            {
                var sum = 0;
                for (var i = 0; i < values.Length; i++)
                {
                    sum += Check(values[i]);
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Unrolled(int start)
            {
                var sum = 0;
                for (var i = 0; i < 4; i++)
                {
                    sum += Check(start + i);
                }
                return sum;
            }

            private struct Numbers(int size)
            {
                private int[] _items = new int[size];
                private int _count = 0;

                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                public void Add(int value)
                {
                    var items = _items;
                    var count = _count;
                    if ((uint)count < (uint)items.Length)
                    {
                        items[count] = value;
                        _count = count + 1;
                    }
                    else
                    {
                        Grow(value);
                    }
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private void Grow(int value)
                {
                    if (_count > 9) throw new InvalidOperationException("full");
                    var items = new int[_items.Length * 2 + 1];
                    Array.Copy(_items, items, _count);
                    _items = items;
                    _items[_count++] = value;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Filled(int size)
            {
                var numbers = new Numbers(size);
                for (
                    var i = 0;
                    i < 20;
                    i++)
                {
                    numbers.Add(i);
                }
            }

            // The line of the frame of the method in the trace of an exception, or -1.
            private static int Line(string trace, string method)
            {
                foreach (var frame in trace.Split('\n'))
                {
                    var line = frame.IndexOf(":line ", StringComparison.Ordinal);
                    if (line >= 0 && frame.Contains("::" + method + " in ")) return int.Parse(frame.AsSpan(line + 6).Trim());
                }
                return -1;
            }

            public static int RareCall(int input)
            {
                try { Filled(input); return 0; } catch (InvalidOperationException error) { return Line(error.StackTrace ?? "", "Filled"); }
            }

            public static int Run(int input)
            {
                string versioned, unrolled;
                try { Versioned(new[] { 1, input + 6, 3 }); versioned = ""; } catch (Exception error) { versioned = error.StackTrace ?? ""; }
                try { Unrolled(input + 4); unrolled = ""; } catch (Exception error) { unrolled = error.StackTrace ?? ""; }
                if (!versioned.Contains("Versioned") || !unrolled.Contains("Unrolled") ||
                    !versioned.Contains(":line ") || !unrolled.Contains(":line "))
                {
                    return -1;
                }
                var hash = 17;
                foreach (var c in versioned + "|" + unrolled) hash = unchecked(hash * 31 + c);
                return hash;
            }
        }
        """;

    [Theory]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    public void ACopiedLoopsFramesReadAsAtO0(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        ICompilationScenarioExecutor executor = new CompilationScenarioExecutor(assets);
        int Trace(FinalWasmOptimization level) => executor.Execute(
            new CompilationScenario("LoopCopyFrames", Source, "EntryPoint", true, WasmTarget.Wasm32, 1, [])
            {
                EmitPortablePdb = true,
                EmitStackTrace = true,
                Optimization = level,
            });

        var unoptimized = Trace(FinalWasmOptimization.O0);

        Assert.NotEqual(-1, unoptimized);
        Assert.Equal(unoptimized, Trace(optimization));
    }

    // The call that makes room in the buffer moves behind the loop, with the loop's step and test. It names the line of
    // the Add it was in, as on desktop, not the line of the loop's test.
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    public void ACallThatLeavesItsLoopKeepsItsLine(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        ICompilationScenarioExecutor executor = new CompilationScenarioExecutor(assets);

        Assert.Equal(1 + Source.Split('\n').ToList().FindIndex(static line => line.Contains("numbers.Add(i);", StringComparison.Ordinal)),
            executor.Execute(new CompilationScenario("LoopCopyFrames", Source, "EntryPoint", true, WasmTarget.Wasm32, 2, [])
            {
                EntryMethodName = "RareCall",
                EmitPortablePdb = true,
                EmitStackTrace = true,
                Optimization = optimization,
            }));
    }
}
