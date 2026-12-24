// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// A finally whose last code is not where one of its nested protected blocks leaves it: the nested block's exit goes
// straight to the finally's end, past code that follows it. Trys, locks, loops, nested finallys and jumps into loops,
// which no single loop form fits, at every preset against desktop.
public sealed class FinallyLeftFromInsideCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O2)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Os)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AFinallyLeftFromInsideSkipsTheCodeThatFollows(FinalWasmOptimization optimization) =>
        runner.Run(new(
            "FinallyLeftFromInsideCorpus" + optimization,
            "NetWasm.Correctness.FinallyLeftFromInside",
            """
            using System;
            using System.Runtime.CompilerServices;

            namespace NetWasm.Correctness.FinallyLeftFromInside;

            public static class EntryPoint
            {
                private static int _bits;
                private static int _asked;
                private static int s;
                private static readonly object _gate = new();

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static bool M()
                {
                    if (++_asked > 40) throw new TimeoutException();
                    return ((_bits >> (_asked % 11)) & 1) != 0;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void GotoEnd()
                {
                    try { s += 7; }
                    finally
                    {
                        try { if (M()) goto done; s += 1; }
                        catch (InvalidOperationException) { s += 3; }
                        s += 100;
                    done:
                        ;
                    }
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void GotoCode()
                {
                    try { s += 7; }
                    finally
                    {
                        try { if (M()) goto done; s += 1; }
                        catch (InvalidOperationException) { s += 3; }
                        s += 100;
                    done:
                        s += 1000;
                    }
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void CatchGoto()
                {
                    try { s += 7; }
                    finally
                    {
                        try { if (M()) throw new InvalidOperationException(); s += 1; }
                        catch (InvalidOperationException) { goto done; }
                        s += 100;
                    done:
                        ;
                    }
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void TwoTrys()
                {
                    try { s += 7; }
                    finally
                    {
                        try { if (M()) goto done; s += 1; }
                        finally { s += 5; }
                        try { if (M()) goto done; s += 10; }
                        finally { s += 50; }
                        s += 100;
                    done:
                        ;
                    }
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void InIf()
                {
                    try { s += 7; }
                    finally
                    {
                        if (M())
                        {
                            try { if (M()) goto done; s += 1; }
                            catch (InvalidOperationException) { s += 3; }
                            s += 100;
                        }
                        s += 10000;
                    done:
                        ;
                    }
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void LoopBreak()
                {
                    try { s += 7; }
                    finally
                    {
                        while (true)
                        {
                            if (M()) { s += 2; break; }
                            try { if (M()) break; if (M()) throw new InvalidOperationException(); s += 100; }
                            catch (InvalidOperationException) { s += 3; }
                            if (M()) break;
                        }
                    }
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void Lock()
                {
                    try { s += 7; }
                    finally
                    {
                        for (var i = 0; i < 4; i++)
                        {
                            lock (_gate) { if (M()) break; if (M()) continue; s += 100; }
                            s += 1;
                        }
                    }
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void Simple()
                {
                    try { s += 7; }
                    finally
                    {
                        while (true)
                        {
                            try { if (M()) break; s += 100; }
                            catch (InvalidOperationException) { s += 3; }
                            if (M()) { s += 7; break; }
                        }
                    }
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void FinallyLockBreak()
                {
                    try { s += 7; }
                    finally
                    {
                        for (var i = 0; i < 3; i++) { lock (_gate) { if (M()) break; s += 20; } s += 1000; }
                    }
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void FinallySwitch()
                {
                    try { s += 7; }
                    finally
                    {
                        switch (s & 3)
                        {
                            case 3:
                            lock (_gate) { if (M()) break; s += 20; }
                            s += 1000; break;
                            default:
                            s += 9; break;
                        }
                    }
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void CatchSwitch()
                {
                    try { throw new FormatException(); }
                    catch (FormatException)
                    {
                        switch (s & 3)
                        {
                            case 0:
                            lock (_gate) { if (M()) break; s += 20; }
                            s += 1000; break;
                            default:
                            s += 9; break;
                        }
                    }
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void DispatchEnd()
                {
                    try { s += 7; }
                    finally
                    {
                        if (M()) goto b;
                    a:
                        s += 1; if (M()) goto done;
                    b:
                        s += 20; if (M()) goto a; if (M()) goto b;
                    done:
                        ;
                    }
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void DispatchThenCode()
                {
                    try { s += 7; }
                    finally
                    {
                        if (M())
                        {
                            if (M()) goto b;
                        a:
                            s += 1; if (M()) goto done;
                        b:
                            s += 20; if (M()) goto a; if (M()) goto after; goto b;
                        }
                    after:
                        s += 1000; if (M()) s += 5;
                    done:
                        ;
                    }
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void DispatchInIf()
                {
                    try { s += 7; }
                    finally
                    {
                        if (M())
                        {
                            if (M()) goto b;
                        a:
                            s += 1; if (M()) goto done;
                        b:
                            s += 20; if (M()) goto a;
                        }
                        s += 1000;
                    done:
                        ;
                    }
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void DispatchAfterTry()
                {
                    try { s += 7; }
                    finally
                    {
                        try { if (M()) goto x; s += 3; }
                        catch (InvalidOperationException) { s += 4; }
                        s += 100; if (M()) goto done;
                    x:
                        if (M()) goto b;
                    a:
                        s += 1; if (M()) goto done;
                    b:
                        s += 20; if (M()) goto a; s += 1000;
                    done:
                        ;
                    }
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void DispatchWithTryExit()
                {
                    try { s += 7; }
                    finally
                    {
                        if (M()) goto b;
                    a:
                        s += 1; if (M()) goto t;
                    b:
                        s += 20; if (M()) goto a; if (M()) goto done;
                    t:
                        try { if (M()) goto done; s += 300; }
                        catch (InvalidOperationException) { s += 4; }
                        s += 1000;
                    done:
                        ;
                    }
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void DispatchInLoop()
                {
                    try { s += 7; }
                    finally
                    {
                        for (var i = 0; i < 3; i++)
                        {
                            if (M()) goto b;
                        a:
                            s += 1; if (M()) goto done;
                        b:
                            s += 20; if (M()) goto a; if (M()) continue; s += 1000;
                        }
                        s += 5000;
                    done:
                        ;
                    }
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void DispatchTryInside()
                {
                    try { s += 7; }
                    finally
                    {
                        if (M()) goto b;
                    a:
                        try { if (M()) goto done; s += 1; }
                        catch (InvalidOperationException) { s += 4; }
                    b:
                        s += 20; if (M()) goto a; s += 1000;
                    done:
                        ;
                    }
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void NestedFinally()
                {
                    try { s += 7; }
                    finally
                    {
                        try { s += 1; }
                        finally { lock (_gate) { if (M()) goto in1; s += 20; } s += 100; in1: ; }
                        if (M()) s += 1000;
                    }
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void NestedInCatch()
                {
                    try { throw new FormatException(); }
                    catch (FormatException)
                    {
                        try { s += 1; }
                        finally { lock (_gate) { if (M()) goto in1; s += 20; } s += 100; in1: ; }
                        s += 1000;
                    }
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void ThrownThrough()
                {
                    try
                    {
                        try { s += 7; if (M()) throw new FormatException(); }
                        finally { lock (_gate) { if (M()) goto in1; s += 20; } s += 100; in1: ; }
                        s += 1000;
                    }
                    catch (FormatException) { s += 50000; }
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int ReturnThrough()
                {
                    try { if (M()) return 5; s += 7; }
                    finally { lock (_gate) { if (M()) goto in1; s += 20; } s += 100; in1: ; }
                    s += 1000; return 9;
                }

                private static void Returned() => s += ReturnThrough() * 100000;

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void ThreeDeep()
                {
                    try { s += 7; }
                    finally
                    {
                        try
                        {
                            try { if (M()) goto done; s += 1; }
                            finally { s += 2; if (M()) s += 4; }
                            if (M()) goto done; s += 10;
                        }
                        catch (InvalidOperationException) { s += 3; }
                        s += 100; if (M()) goto done; s += 1000;
                    done:
                        ;
                    }
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void LoopOfTrys()
                {
                    try { s += 7; }
                    finally
                    {
                        while (M())
                        {
                            try { if (M()) goto done; if (M()) continue; s += 1; }
                            finally { s += 2; }
                            s += 10;
                        }
                        s += 100;
                    done:
                        ;
                    }
                }

                public static int Run(int input)
                {
                    var hash = 17;
                    for (var bits = 0; bits < 16; bits++)
                    {
                        _bits = bits * 0x2F5 ^ (bits << 7) ^ 0x155 * (bits & 1);
                        _asked = 0;
                        s = 0;
                        var result = 0;
                        try
                        {
                            switch (input)
                            {
                                case 0: GotoEnd(); break;
                                case 1: GotoCode(); break;
                                case 2: CatchGoto(); break;
                                case 3: TwoTrys(); break;
                                case 4: InIf(); break;
                                case 5: LoopBreak(); break;
                                case 6: Lock(); break;
                                case 7: Simple(); break;
                                case 8: FinallyLockBreak(); break;
                                case 9: FinallySwitch(); break;
                                case 10: CatchSwitch(); break;
                                case 11: DispatchEnd(); break;
                                case 12: DispatchThenCode(); break;
                                case 13: DispatchInIf(); break;
                                case 14: DispatchAfterTry(); break;
                                case 15: DispatchWithTryExit(); break;
                                case 16: DispatchInLoop(); break;
                                case 17: DispatchTryInside(); break;
                                case 18: NestedFinally(); break;
                                case 19: NestedInCatch(); break;
                                case 20: ThrownThrough(); break;
                                case 21: Returned(); break;
                                case 22: ThreeDeep(); break;
                                case 23: LoopOfTrys(); break;
                            }
                        }
                        catch (TimeoutException) { result = 1; }
                        catch (FormatException) { result = 2; }
                        hash = unchecked(hash * 31 + result);
                        hash = unchecked(hash * 31 + s);
                        hash = unchecked(hash * 31 + _asked);
                    }
                    return hash;
                }

                public static int Trace() => 0;
            }
            """,
            [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23]));
}
