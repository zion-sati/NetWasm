// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// A loop whose body holds two protected regions (lock, or try/finally), returning from inside each, with a path that
// goes round the loop again: upstream TPL Dataflow's JoinBlockTarget<T>.ConsumeOnePostponedMessage. The first region's
// continuation that returns was not taken as terminal, since the other one reaches it round the loop (through the
// region again), so a dispatcher over the code to the method's end took both, and its exit to the loop's head fell out
// into the second region. Optimized structuring failed the edge check with NW1011: the block that goes round the loop
// "reaches block M instead of block N", N the loop's head.
public sealed class LoopProtectedRegionReturnCompilationTests
{
    private const string Source = """
        using System;
        using System.Threading;

        public sealed class Shape
        {
            private readonly object _lock = new();
            private readonly int[] _postponed;
            private int _postponedCount;
            private readonly int[] _messages = new int[16];
            private int _messageCount;
            private bool _declining;

            public Shape(int[] postponed, bool declining)
            {
                _postponed = postponed;
                _postponedCount = postponed.Length;
                _declining = declining;
            }

            public int Sum
            {
                get
                {
                    var sum = 0;
                    for (var index = 0; index < _messageCount; index++) sum = sum * 10 + _messages[index];
                    return sum;
                }
            }

            private bool TryPop(out int value)
            {
                if (_postponedCount == 0) { value = 0; return false; }
                value = _postponed[--_postponedCount];
                return true;
            }

            // Two locks, each returning from inside; a skipped message goes round the loop again.
            public bool TakeOne(int skip)
            {
                while (true)
                {
                    int next;
                    bool flag;
                    lock (_lock)
                    {
                        flag = _messageCount < 10;
                        if (_declining || !flag || !TryPop(out next))
                            return false;
                    }

                    bool consumed = next != skip;
                    if (consumed)
                    {
                        lock (_lock)
                        {
                            if (flag) _messages[_messageCount++] = next;
                            return true;
                        }
                    }
                }
            }

            // The second region as try/finally around Monitor.Exit.
            public bool TakeOneFinally(int skip)
            {
                while (true)
                {
                    int next;
                    lock (_lock)
                    {
                        if (!TryPop(out next))
                            return false;
                    }

                    if (next != skip)
                    {
                        Monitor.Enter(_lock);
                        try
                        {
                            _messages[_messageCount++] = next;
                            return true;
                        }
                        finally
                        {
                            Monitor.Exit(_lock);
                        }
                    }
                }
            }

            // The return after the second region, still inside the loop.
            public bool TakeOneAfter(int skip)
            {
                while (true)
                {
                    int next;
                    bool flag;
                    lock (_lock)
                    {
                        flag = _messageCount < 10;
                        if (_declining || !flag || !TryPop(out next))
                            return false;
                    }

                    if (next != skip)
                    {
                        lock (_lock)
                        {
                            if (flag) _messages[_messageCount++] = next;
                        }
                        return true;
                    }
                }
            }
        }

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                var mode = input % 3;
                var skip = input / 3 % 5;
                var shape = new Shape(new[] { 1, 2, 3, 4 }, input >= 100);
                var takes = 0;
                for (var round = 0; round < 4; round++)
                {
                    var took = mode switch
                    {
                        0 => shape.TakeOne(skip),
                        1 => shape.TakeOneFinally(skip),
                        _ => shape.TakeOneAfter(skip),
                    };
                    takes = takes * 2 + (took ? 1 : 0);
                }
                return takes * 100000 + shape.Sum;
            }
        }
        """;


    // Edge shapes: both regions try/finally with a finally counting on every path (a continue from inside the second);
    // the first region a try/catch whose catches return; three regions; a break out of the loop after the second; and
    // the shape in an outer loop.
    private const string EdgeSource = """
        using System;
        using System.Threading;

        public static class Regions
        {
            private static readonly object Gate = new();
            public static int Cleanups;

            // Both regions try/finally, each finally counting: every path, the returns from inside included, runs its
            // finally once.
            public static int FinallyCounts(int[] items, int skip)
            {
                var index = 0;
                while (true)
                {
                    int item;
                    try
                    {
                        if (index >= items.Length) return -1;
                        item = items[index++];
                    }
                    finally
                    {
                        Cleanups += 1;
                    }

                    if (item != skip)
                    {
                        try
                        {
                            if (item > 100) continue;
                            return item;
                        }
                        finally
                        {
                            Cleanups += 10;
                        }
                    }
                }
            }

            // The first region a try/catch whose catch returns, the second a lock returning from inside.
            public static int CatchReturns(int[] items, int skip)
            {
                var index = 0;
                while (true)
                {
                    int item;
                    try
                    {
                        item = items[index++];
                        if (item < 0) throw new InvalidOperationException();
                    }
                    catch (InvalidOperationException)
                    {
                        return -2;
                    }
                    catch (IndexOutOfRangeException)
                    {
                        return -1;
                    }

                    if (item != skip)
                    {
                        lock (Gate)
                        {
                            Cleanups += 100;
                            return item;
                        }
                    }
                }
            }

            // Three locks: returning from inside the first and the third, and going round the loop from between them.
            public static int ThreeRegions(int[] items, int skip)
            {
                var index = 0;
                while (true)
                {
                    int item;
                    lock (Gate)
                    {
                        if (index >= items.Length) return -1;
                        item = items[index++];
                    }

                    bool odd;
                    lock (Gate)
                    {
                        odd = (item & 1) != 0;
                    }

                    if (item != skip)
                    {
                        lock (Gate)
                        {
                            return odd ? -item : item;
                        }
                    }
                }
            }

            // Returning from inside the first lock; the second has no return and is followed by a break out of the
            // loop.
            public static int BreakAfter(int[] items, int skip)
            {
                var index = 0;
                var total = 0;
                while (true)
                {
                    int item;
                    lock (Gate)
                    {
                        if (index >= items.Length) return -total;
                        item = items[index++];
                    }

                    if (item != skip)
                    {
                        lock (Gate)
                        {
                            total += item;
                        }
                        if (total > 5) break;
                    }
                }
                return total * 1000;
            }

            // The shape inside an outer loop: the inner loop breaks out to the outer loop from inside and after its
            // regions, and returns from inside the second.
            public static int Nested(int[] items, int skip)
            {
                var sum = 0;
                for (var round = 0; round < 3; round++)
                {
                    var index = round;
                    while (true)
                    {
                        int item;
                        lock (Gate)
                        {
                            if (index >= items.Length) { sum -= 1; break; }
                            item = items[index++];
                        }

                        if (item != skip)
                        {
                            lock (Gate)
                            {
                                sum += item * (round + 1);
                                if (item > 3) return sum;
                            }
                            break;
                        }
                    }
                }
                return sum;
            }
        }

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                Regions.Cleanups = 0;
                var mode = input % 5;
                var skip = input / 5 % 6;
                var items = input >= 300 ? new int[0]
                    : input >= 200 ? new[] { 3, -4 }
                    : input >= 100 ? new[] { 2, 203, -4, 1 }
                    : new[] { 1, 2, 3, 4 };
                var result = mode switch
                {
                    0 => Regions.FinallyCounts(items, skip),
                    1 => Regions.CatchReturns(items, skip),
                    2 => Regions.ThreeRegions(items, skip),
                    3 => Regions.BreakAfter(items, skip),
                    _ => Regions.Nested(items, skip),
                };
                return result * 10000 + Regions.Cleanups;
            }
        }
        """;

    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.None)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O0)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O1)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.Oz)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O3)]
    public void ALoopReturningFromInsideTwoProtectedRegionsCompilesAndRunsAsOnDesktop(
        WasmTarget target, FinalWasmOptimization preset)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("LoopProtectedRegionReturn", Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Target: target, Optimization: preset));

        // As desktop .NET computes them: each mode with no skip, skipping 2 and skipping 4 (the first popped), and a
        // declining shape.
        foreach (var (input, expected) in new[]
        {
            (0, 1500000 + 4321), (1, 1500000 + 4321), (2, 1500000 + 4321),
            (6, 1400000 + 431), (7, 1400000 + 431), (8, 1400000 + 431),
            (12, 1400000 + 321), (13, 1400000 + 321), (14, 1400000 + 321),
            (102, 0),
        })
        {
            Assert.Equal(expected,
                ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, input, target, result.StaticDataEnd));
        }
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.None)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O0)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O1)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.Oz)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O3)]
    public void EdgeShapesOfTheLoopCompileAndRunAsOnDesktop(WasmTarget target, FinalWasmOptimization preset)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("LoopProtectedRegionReturnEdges", EdgeSource);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Target: target, Optimization: preset));

        // As desktop .NET computes them: input % 5 picks the method, input / 5 % 6 the item skipped, and the hundreds
        // the items (1..4; 2, 203, -4, 1; 3, -4; none).
        foreach (var (input, expected) in new[]
        {
            (0, 10011), (1, 10100), (2, -10000), (3, 60000000), (4, 140000),
            (5, 20012), (6, 20100), (7, 20000), (8, 90000000), (9, 150000),
            (13, 80000000), (14, 160000), (18, 70000000), (19, 170000),
            (100, -39977), (101, 2030100), (102, -2030000), (103, 2030000000), (104, 2030000),
            (108, 2050000000), (109, 4080000),
            (200, 30011), (201, 30100), (202, -30000), (203, 10000), (204, -60000),
            (225, -39988), (226, -20000), (227, -40000), (228, 40000), (229, -130000),
            (300, -9999), (301, -10000), (302, -10000), (303, 0), (304, -30000),
        })
        {
            Assert.Equal(expected,
                ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, input, target, result.StaticDataEnd));
        }
    }
}
