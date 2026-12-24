// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// A filtered handler that continues the loop around its try and can also leave it: the try is laid out more than once,
// and its filter is one function. At every preset against desktop.
public sealed class FilteredHandlerInLoopCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O2)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Os)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AHandlerContinuesOrLeavesTheLoop(FinalWasmOptimization optimization) =>
        runner.Run(new(
            "FilteredHandlerInLoopCorpus" + optimization,
            "NetWasm.Correctness.FilteredHandlerInLoop",
            """
            using System;
            using System.Runtime.CompilerServices;

            namespace NetWasm.Correctness.FilteredHandlerInLoop;

            public static class EntryPoint
            {
                private static int _log, _left;

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void Log(int value) => _log = unchecked(_log * 31 + value);

                // True a few times, then false.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static bool More() => --_left > 0;

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static bool Test(int value) { Log(value); return value % 3 != 0; }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void Work(int value)
                {
                    Log(value);
                    if ((value & 1) != 0) throw new InvalidOperationException();
                    if ((value & 4) != 0) throw new FormatException();
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void ContinueOrReturn(int x)
                {
                    while (true)
                    {
                        try { Work(x++); }
                        catch (Exception) when (Test(x)) { Log(2); if (x < 5) { if (!More()) return; continue; } }
                        if (!More()) break;
                    }
                    Log(3);
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int TwoFilters(int x)
                {
                    while (true)
                    {
                        try { Work(x++); }
                        catch (InvalidOperationException) when (Test(x)) { if (!More()) return x; continue; }
                        catch (FormatException e) when (Test(x + 1) && e.Message.Length > 0) { if (!More()) return -x; }
                        if (!More()) break;
                    }
                    return 7;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int FilterAndCatch(int x)
                {
                    do
                    {
                        try { Work(x++); Log(4); }
                        catch (InvalidOperationException) when (Test(x)) { if (x > 6) return x; continue; }
                        catch (Exception) { if (!More()) return 1; continue; }
                        Log(5);
                    }
                    while (More());
                    return 2;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Nested(int x)
                {
                    while (true)
                    {
                        try
                        {
                            while (true)
                            {
                                try { Work(x++); }
                                catch (InvalidOperationException) when (Test(x)) { if (!More()) return x; continue; }
                                if (!More()) break;
                            }
                            Work(x + 4);
                        }
                        catch (Exception) when (Test(x + 1)) { Log(6); if (!More()) return 8; continue; }
                        finally { Log(7); }
                        if (!More()) break;
                    }
                    return 9;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int CodeAfter(int x)
                {
                    while (true)
                    {
                        try { Work(x++); }
                        catch (Exception) when (Test(x)) { if (x > 9) return x; if (!More()) break; continue; }
                        for (var i = 0; i < 2; i++) Log(i);
                        if (!More()) return 3;
                    }
                    try { Work(x); } catch (Exception) when (Test(x)) { Log(8); }
                    return 4;
                }

                private static int Caught(Func<int, int> body, int x)
                {
                    try { return body(x); }
                    catch (Exception e) { return e is FormatException ? 100 : 200; }
                }

                public static int Run(int input)
                {
                    _log = 1;
                    var result = 0;
                    for (var x = input; x < input + 5; x++)
                    {
                        for (var left = 1; left < 7; left++)
                        {
                            _left = left; result = result * 31 + Caught(v => { ContinueOrReturn(v); return 5; }, x);
                            _left = left; result = result * 31 + Caught(TwoFilters, x);
                            _left = left; result = result * 31 + Caught(FilterAndCatch, x);
                            _left = left; result = result * 31 + Caught(Nested, x);
                            _left = left; result = result * 31 + Caught(CodeAfter, x);
                        }
                    }
                    return unchecked(result * 31 + _log);
                }

                public static int Trace() => 0;
            }
            """,
            [0, 1, 8])
        {
            Optimization = optimization,
            ExecuteWasm64 = true,
        });
}
