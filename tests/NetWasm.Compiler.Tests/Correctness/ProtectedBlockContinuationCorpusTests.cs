// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Protected blocks that are left in several ways, which meet before the next protected block of the same loop, try or
// handler, or of which one goes around the loop and another leaves it: layouts in place have no form for these, and
// they are laid out through a dispatcher (DispatchedLayoutFallbackBuilder). At every preset against desktop.
public sealed class ProtectedBlockContinuationCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O2)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Os)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void WaysOutOfAProtectedBlockGoWhereTheyAreWritten(FinalWasmOptimization optimization) =>
        runner.Run(new(
            "ProtectedBlockContinuationCorpus" + optimization,
            "NetWasm.Correctness.ProtectedBlockContinuations",
            """
            using System;
            using System.Runtime.CompilerServices;

            namespace NetWasm.Correctness.ProtectedBlockContinuations;

            public static class EntryPoint
            {
                private static int _log, _steps;
                private static uint _random;

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void Log(int value) => _log = unchecked(_log * 31 + value);

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static bool Choose()
                {
                    _random = unchecked(_random * 1664525u + 1013904223u);
                    return _random >> 28 > 8;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static bool More() => --_steps > 0;

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void Work(int value)
                {
                    Log(value);
                    if (Choose()) throw new InvalidOperationException();
                }

                // Two ways out of a try that meet before the next try of the loop.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int MeetInALoop(int x)
                {
                    while (More())
                    {
                        try { Work(1); }
                        catch (Exception) { if (Choose()) goto First; }
                        Log(10);
                    First:
                        Log(100);
                        try { Work(2); }
                        catch (Exception) { if (Choose()) goto Second; }
                        Log(20);
                    Second:
                        Log(200);
                        try { Work(3); }
                        catch (Exception) { if (Choose()) goto Third; }
                        Log(30);
                    Third:
                        Log(300);
                    }
                    return x;
                }

                // One way out goes on around the loop, and another leaves it for a try after it.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int LeaveForATry(int x)
                {
                    while (true)
                    {
                        try { Work(4); }
                        catch (InvalidOperationException) { if (Choose()) break; }
                        if (!More()) return x;
                    }
                    try { Work(5); }
                    catch (Exception) { Log(6); }
                    return x + 1;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int LeaveForATryFromSeveral(int x)
                {
                    while (true)
                    {
                        try { Work(7); } catch (Exception) { if (Choose()) break; }
                        Log(8);
                        try { Work(9); } catch (Exception) { if (Choose()) break; }
                        Log(11);
                        for (var i = 0; i < 2; i++) Log(i);
                        if (!More()) return x;
                    }
                    try { Work(12); }
                    finally { Log(13); }
                    return x + 2;
                }

                // Two ways out that meet inside a protected block, which starts with their try.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int MeetInATry(int x)
                {
                    try
                    {
                        try { Work(14); }
                        catch (Exception) { if (Choose()) goto First; }
                        Log(15);
                    First:
                        Log(16);
                        try { Work(17); }
                        catch (InvalidOperationException) { if (Choose()) goto Last; }
                        try { Work(18); }
                        catch (Exception) { Log(19); if (Choose()) goto Outside; }
                    Last:
                        Log(20);
                        Work(21);
                    }
                    catch (InvalidOperationException) when (Choose()) { Log(22); if (Choose()) return x; }
                    finally { Log(23); }
                    Log(24);
                Outside:
                    Log(25);
                    return x + 3;
                }

                // The same in a handler and in a finally block.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int MeetInHandlers(int x)
                {
                    while (More())
                    {
                        try { Work(26); Work(27); }
                        catch (Exception)
                        {
                            try { Work(28); }
                            catch (Exception) { if (Choose()) goto First; }
                            Log(29);
                        First:
                            Log(30);
                            try { Work(31); } catch (Exception) { if (Choose()) continue; }
                            Log(32);
                        }
                        finally
                        {
                            while (More())
                            {
                                try { Work(33); }
                                catch (Exception) { if (Choose()) goto Second; }
                                Log(34);
                            Second:
                                Log(35);
                                try { Work(36); } catch (Exception) { Log(37); }
                            }
                        }
                    }
                    return x + 4;
                }

                // One handler goes on after a finally block, another leaves the whole try around it for the loop, and
                // the try after them is left for the code after the loop.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int LeaveThroughAFinally(int x)
                {
                    while (true)
                    {
                        if (!More()) break;
                        try
                        {
                            try { Work(38); if (Choose()) throw new FormatException(); }
                            catch (FormatException) { Log(39); if (Choose()) goto First; }
                            catch (Exception) when (x > 3) { Log(40); if (Choose()) continue; }
                            finally { Log(41); }
                        First:
                            Log(42);
                        }
                        catch (Exception) { Log(43); }
                        try { Work(44); }
                        catch (Exception) when (Choose()) { Log(45); if (Choose()) break; }
                        Log(46);
                    }
                    return x + 5;
                }

                private static int Caught(Func<int, int> body, int x)
                {
                    try { return body(x); }
                    catch (InvalidOperationException) { return -1; }
                }

                public static int Run(int input)
                {
                    _log = 1;
                    var result = 0;
                    Func<int, int>[] bodies =
                    [
                        MeetInALoop, LeaveForATry, LeaveForATryFromSeveral, MeetInATry, MeetInHandlers,
                        LeaveThroughAFinally,
                    ];
                    foreach (var body in bodies)
                    {
                        for (var seed = 0; seed < 40; seed++)
                        {
                            _steps = 12;
                            _random = (uint)(seed * 7919 + input);
                            result = unchecked(result * 31 + Caught(body, seed));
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
