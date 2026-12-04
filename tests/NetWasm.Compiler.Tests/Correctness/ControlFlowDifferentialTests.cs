// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness;

public sealed class ControlFlowDifferentialTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void DebugAndReleaseControlFlowMatchesDesktopDotNet()
    {
        runner.Run(new(
            "ControlFlowDifferential",
            "NetWasm.Correctness.ControlFlow",
            """
            namespace NetWasm.Correctness.ControlFlow;

            public enum Mode
            {
                Zero,
                One,
                Many,
            }

            public static class EntryPoint
            {
                private static int _trace;

                public static int Run(int input)
                {
                    _trace = 1;
                    var total = input > 0 && input < 100 ? 3 : 5;
                    total += input == 0 || input == 41 ? 7 : 11;

                    var index = 0;
                    while (index < input % 3)
                    {
                        total += index++;
                    }
                    do
                    {
                        total++;
                    }
                    while (total < 0);
                    for (var outer = 0; outer < 3; outer++)
                    {
                        for (var inner = 0; inner < 3; inner++)
                        {
                            if (inner == 0) continue;
                            if (outer == 2) break;
                            total += outer + inner;
                        }
                    }
                    foreach (var value in new[] { 1, 2, 3 })
                    {
                        total += value;
                    }

                    var mode = input switch
                    {
                        0 => Mode.Zero,
                        1 => Mode.One,
                        _ => Mode.Many,
                    };
                    total += mode switch
                    {
                        Mode.Zero => 13,
                        Mode.One => 17,
                        _ => 19,
                    };
                    total += input switch
                    {
                        -100 => 23,
                        4 => 29,
                        41 => 31,
                        _ => 37,
                    };
                    var text = input == 41 ? "answer" : input == 0 ? "zero" : "other";
                    total += text switch
                    {
                        "answer" => 41,
                        "zero" => 43,
                        _ => 47,
                    };

                    var turns = 0;
                Backward:
                    turns++;
                    if (turns < 2) goto Backward;
                    if (input < 0) goto Negative;
                    total += 53;
                    goto Done;
                Negative:
                    total += 59;
                Done:
                    _trace = total;
                    return total;
                }

                public static int Trace() => _trace;
            }
            """,
            [-100, -1, 0, 1, 4, 41, 100]));
    }

    // A short read leaves two nested loops for the code after the outer one, and so does a switch's default arm, as
    // ImageSharp's PngDecoderCore.DecodePixelData does when a PNG's image data ends early or a filter is unknown.
    [Fact]
    public void ABranchOutOfTwoLoopsReachesTheCodeAfterBoth()
    {
        runner.Run(new(
            "NestedLoopExitDifferential",
            "NetWasm.Correctness.NestedLoopExit",
            """
            using System;
            using System.Threading;

            namespace NetWasm.Correctness.NestedLoopExit;

            public sealed class Source(int[] data)
            {
                private int _position;

                public int Read(int[] buffer, int offset, int count)
                {
                    var read = Math.Min(count, Math.Min(2, data.Length - _position));
                    for (var index = 0; index < read; index++)
                    {
                        buffer[offset + index] = data[_position++];
                    }
                    return read;
                }
            }

            public sealed class Owner : IDisposable
            {
                public static int Disposed;

                public void Dispose() => Disposed++;
            }

            public static class EntryPoint
            {
                private static bool _done;
                private static int _handling;
                private static int _trace;

                public static int Run(int input)
                {
                    var length = Math.Abs(input) % 23;
                    var data = new int[length];
                    for (var index = 0; index < length; index++)
                    {
                        data[index] = index % 4 == 0 ? (Math.Abs(input) / 7 + index) % 7 : index;
                    }
                    _handling = Math.Abs(input) % 5;
                    _done = false;
                    Owner.Disposed = 0;
                    try
                    {
                        var total = Decode(new Source(data), 5, 3, input % 2 == 0 ? new Owner() : null, CancellationToken.None);
                        _trace = total;
                        return total * 100 + (_done ? 10 : 0) + Owner.Disposed;
                    }
                    catch (InvalidOperationException)
                    {
                        return -1000 - (_done ? 10 : 0) - Owner.Disposed;
                    }
                }

                private static int Decode(Source source, int height, int width, IDisposable? owner, CancellationToken token)
                {
                    var row = 0;
                    var read = 0;
                    var total = 0;
                    var scan = new int[width + 1];
                    while (row < height)
                    {
                        token.ThrowIfCancellationRequested();
                        var length = width + 1;
                        while (read < length)
                        {
                            var bytes = source.Read(scan, read, length - read);
                            if (bytes <= 0)
                            {
                                goto Exit;
                            }
                            read += bytes;
                        }
                        read = 0;
                        switch (scan[0])
                        {
                            case 0:
                                break;
                            case 1:
                                total += scan[1];
                                break;
                            case 2:
                                total += 2 * scan[2];
                                break;
                            case 3:
                                total += 3 * scan[3];
                                break;
                            case 4:
                                total += scan[1] * scan[2];
                                break;
                            default:
                                if (_handling is 2 or 3)
                                {
                                    goto Exit;
                                }
                                Throw();
                                break;
                        }
                        total = total * 7 + row;
                        row++;
                    }
                Exit:
                    _done = true;
                    owner?.Dispose();
                    return total;
                }

                private static void Throw() => throw new InvalidOperationException("unknown filter");

                public static int Trace() => _trace;
            }
            """,
            [-45, -9, 0, 1, 3, 4, 7, 8, 12, 15, 16, 19, 22, 23, 30, 44, 51, 66, 70, 95]));
    }

    // Every way out of nested loops to the outer loop's own exit reaches it: out of three loops, out of for, do-while,
    // endless and foreach loops (whose enumerators a finally disposes), from a switch arm, with the exit reached by a
    // goto and by the outer loop's condition, inside a try, and across try regions: a leave out of loops in a try, a
    // loop around a try, two leave targets, endless loops in a try, a catch in the inner loop and a using in the outer
    // one. Each innermost loop counts its iterations, so code that misses the exit returns a wrong value instead of
    // running forever. Jumps to a label after more code are the controls.
    [Fact]
    public void EveryExitFromNestedLoopsReachesItsTarget()
    {
        runner.Run(new(
            "NestedLoopExitsDifferential",
            "NetWasm.Correctness.NestedLoopExits",
            """
            using System;
            using System.Collections.Generic;

            namespace NetWasm.Correctness.NestedLoopExits;

            public sealed class Owner : IDisposable
            {
                public static int Disposed;
                public void Dispose() => Disposed++;
            }

            public static class EntryPoint
            {
                private const int Budget = 10_000;
                private static int _trace;
                private static int _guard;

                public static int Run(int input)
                {
                    var value = Math.Abs(input);
                    var result = 17;
                    result = result * 31 + ThreeDeep(value);
                    result = result * 31 + ForLoops(value);
                    result = result * 31 + PostTested(value);
                    result = result * 31 + Endless(value);
                    result = result * 31 + Enumerated(value);
                    result = result * 31 + Switched(value);
                    result = result * 31 + Protected(value);
                    result = result * 31 + AfterMoreCode(value);
                    result = result * 31 + NextOuter(value);
                    result = result * 31 + LeaveFromNested(value);
                    result = result * 31 + OuterAroundTry(value);
                    result = result * 31 + TwoLeaveTargets(value);
                    result = result * 31 + EndlessInTry(value);
                    result = result * 31 + CatchInInner(value);
                    result = result * 31 + UsingInOuter(value);
                    _trace = result;
                    return result;
                }

                public static int Trace() => _trace;

                private static bool Spent() => ++_guard > Budget;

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

                private static int ForLoops(int value)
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

                private static int PostTested(int value)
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
                            if (i * 3 + j == value % 13) goto Exit;
                            total += i ^ j;
                            j++;
                        }
                        while (j < 3);
                        i++;
                    }
                    while (i < 4);
                Exit:
                    return total * 5 + i;
                }

                private static int Endless(int value)
                {
                    _guard = 0;
                    var total = 0;
                    var i = 0;
                    while (true)
                    {
                        var j = 0;
                        while (true)
                        {
                            if (Spent()) return -1;
                            if (i * 5 + j == value % 23) goto Exit;
                            if (j == 4) break;
                            total += j;
                            j++;
                        }
                        if (++i == 4) break;
                    }
                Exit:
                    return total * 7 + i;
                }

                private static IEnumerable<int> Values(int count)
                {
                    for (var index = 0; index < count; index++)
                    {
                        yield return index;
                    }
                }

                private static int Enumerated(int value)
                {
                    _guard = 0;
                    var total = 0;
                    var lists = new List<List<int>> { new() { 1, 2, 3 }, new() { 4, 5 }, new() { 6, 7, 8, 9 } };
                    foreach (var list in lists)
                    {
                        foreach (var item in list)
                        {
                            if (Spent()) return -1;
                            if (item == value % 11) goto Listed;
                            total += item;
                        }
                    }
                Listed:
                    foreach (var outer in Values(4))
                    {
                        foreach (var inner in Values(3))
                        {
                            if (Spent()) return -1;
                            if (outer * 3 + inner == value % 15) goto Exit;
                            total += inner;
                        }
                    }
                Exit:
                    return total;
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

                private static int AfterMoreCode(int value)
                {
                    _guard = 0;
                    var total = 0;
                    for (var i = 0; i < 4; i++)
                    {
                        for (var j = 0; j < 4; j++)
                        {
                            if (Spent()) return -1;
                            if (i * 4 + j == value % 21) goto Done;
                            total += j;
                        }
                    }
                    total += 40;
                Done:
                    return total;
                }

                private static int NextOuter(int value)
                {
                    _guard = 0;
                    var total = 0;
                    for (var i = 0; i < 6; i++)
                    {
                        for (var j = 0; j < 6; j++)
                        {
                            if (Spent()) return -1;
                            if ((i + j) % 5 == value % 5) goto Next;
                            total += j;
                        }
                        total += 100;
                    Next:
                        total += 7;
                    }
                    return total;
                }

                private static int LeaveFromNested(int value)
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
                                total += j;
                                j++;
                            }
                            i++;
                        }
                    }
                    finally
                    {
                        total += 10;
                    }
                Exit:
                    return total * 13 + i;
                }

                private static int OuterAroundTry(int value)
                {
                    _guard = 0;
                    var total = 0;
                    var i = 0;
                    while (i < 4)
                    {
                        try
                        {
                            var j = 0;
                            while (j < 4)
                            {
                                if (Spent()) return -1;
                                if (i * 4 + j == value % 19) goto Exit;
                                total += j;
                                j++;
                            }
                        }
                        finally
                        {
                            total += 1;
                        }
                        i++;
                    }
                Exit:
                    return total * 13 + i;
                }

                private static int TwoLeaveTargets(int value)
                {
                    _guard = 0;
                    var total = 0;
                    var i = 0;
                    while (i < 5)
                    {
                        try
                        {
                            var j = 0;
                            while (j < 4)
                            {
                                if (Spent()) return -1;
                                if (i * 4 + j == value % 23) goto Exit;
                                if (j == value % 6) goto Next;
                                total += j;
                                j++;
                            }
                        }
                        finally
                        {
                            total += 1;
                        }
                        total += 20;
                    Next:
                        i++;
                    }
                Exit:
                    return total * 13 + i;
                }

                private static int EndlessInTry(int value)
                {
                    _guard = 0;
                    var total = 0;
                    var i = 0;
                    try
                    {
                        while (true)
                        {
                            var j = 0;
                            while (true)
                            {
                                if (Spent()) return -1;
                                if (i * 5 + j == value % 23) goto Exit;
                                if (j == 4) break;
                                total += j;
                                j++;
                            }
                            if (++i == 4) goto Exit;
                        }
                    }
                    finally
                    {
                        total += 3;
                    }
                Exit:
                    return total * 7 + i;
                }

                private static int CatchInInner(int value)
                {
                    _guard = 0;
                    var total = 0;
                    var i = 0;
                    while (i < 4)
                    {
                        var j = 0;
                        while (j < 4)
                        {
                            if (Spent()) return -1;
                            try
                            {
                                if (i * 4 + j == value % 19) goto Exit;
                                if (j == value % 5) throw new InvalidOperationException();
                                total += j;
                            }
                            catch (InvalidOperationException)
                            {
                                total += 100;
                            }
                            j++;
                        }
                        i++;
                    }
                Exit:
                    return total * 13 + i;
                }

                private static int UsingInOuter(int value)
                {
                    _guard = 0;
                    Owner.Disposed = 0;
                    var total = 0;
                    var i = 0;
                    while (i < 4)
                    {
                        using (new Owner())
                        {
                            var j = 0;
                            while (j < 4)
                            {
                                if (Spent()) return -1;
                                if (i * 4 + j == value % 19) goto Exit;
                                if (j == value % 7) break;
                                total += j;
                                j++;
                            }
                        }
                        i++;
                    }
                Exit:
                    return total * 13 + i * 3 + Owner.Disposed;
                }
            }
            """,
            [-45, -9, 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 26, 28, 30, 44,
                51, 66, 69, 70, 95]));
    }
}
