// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// A value's two comparisons with the ends of a range are one comparison of its distance from the lower end. Every method is
// asked about both ends, their neighbors and the ends of its type.
public sealed class RangeTestCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void RangeTestsMatchDesktopDotNet(FinalWasmOptimization optimization) =>
        runner.Run(new(
            "RangeTestCorpus",
            "NetWasm.Correctness.RangeTests",
            Source,
            [.. Enumerable.Range(0, 9)])
        {
            Optimization = optimization,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });

    private const string Source = """
            using System;
            using System.Runtime.CompilerServices;

            namespace NetWasm.Correctness.RangeTests;

            public static class EntryPoint
            {
                private static readonly long[] Edges =
                [
                    0, 1, 9, 10, 11, 47, 48, 57, 58, 64, 65, 90, 91, 96, 97, 122, 123, 127, 128, 200, 254, 255, 256, 65534, 65535,
                    int.MaxValue - 1, int.MaxValue, uint.MaxValue - 1, uint.MaxValue, uint.MaxValue + 1L, 5_000_000_000, 5_000_000_001,
                    long.MaxValue - 1, long.MaxValue, long.MinValue, long.MinValue + 1, int.MinValue, int.MinValue + 1,
                    -5_000_000_001, -5_000_000_000, -129, -128, -21, -20, -19, -11, -10, -9, -2, -1,
                ];

                private static int _trace;

                public static int Trace() => _trace;

                public static int Run(int input)
                {
                    var hash = 17;
                    foreach (var edge in Edges)
                    {
                        var result = input switch
                        {
                            0 => Chars(unchecked((char)edge)),
                            1 => Bytes(unchecked((byte)edge)) * 16 + SignedBytes(unchecked((sbyte)edge)),
                            2 => Ints(unchecked((int)edge)),
                            3 => UnsignedInts(unchecked((uint)edge)),
                            4 => Longs(edge),
                            5 => UnsignedLongs(unchecked((ulong)edge)),
                            6 => Unjoined(unchecked((int)edge), edge),
                            7 => Values(unchecked((int)edge)),
                            _ => Scan(unchecked((char)edge)),
                        };
                        hash = unchecked(hash * 31 + result);
                    }
                    _trace = hash;
                    return hash;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Chars(char c)
                {
                    var result = 0;
                    if (c >= '0' && c <= '9') result += 1;
                    if (c < '0' || c > '9') result += 2;
                    if (!(c >= 'a' && c <= 'z')) result += 4;
                    if ('A' <= c && 'Z' >= c) result += 8;
                    if (c is >= 'a' and <= 'z' or >= 'A' and <= 'Z') result += 16;
                    if (c is >= '0' and <= '9' or >= 'a' and <= 'f' or >= 'A' and <= 'F') result += 32;
                    if (c <= '9' && c >= '0') result += 64;
                    if (c > '9' || c < '0') result += 128;
                    return result;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Bytes(byte b)
                {
                    var result = 0;
                    if (b >= 65 && b <= 90) result += 1;
                    if (b < 128 || b > 200) result += 2;
                    if (b >= 1 && b <= 254) result += 4;
                    if (b > 0 && b < 255) result += 8;
                    return result;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int SignedBytes(sbyte b)
                {
                    var result = 0;
                    if (b >= -10 && b <= 10) result += 1;
                    if (b < -20 || b > -10) result += 2;
                    if (b > -128 && b < 127) result += 4;
                    return result;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Ints(int x)
                {
                    var result = 0;
                    if (x >= 0 && x < 10) result += 1;
                    if (x >= -20 && x <= 10) result += 2;
                    if (x < -20 || x > -10) result += 4;
                    if (x > int.MinValue && x < int.MaxValue) result += 8;
                    if (x <= int.MinValue + 1 || x >= int.MaxValue - 1) result += 16;
                    if (-20 < x && 10 > x) result += 32;
                    if (x >= -1 && x <= int.MaxValue - 1) result += 64;
                    return result;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int UnsignedInts(uint x)
                {
                    var result = 0;
                    if (x >= 10 && x < 200) result += 1;
                    if (x < 10 || x >= 0xFFFF_FFFE) result += 2;
                    if (x > 0 && x < uint.MaxValue) result += 4;
                    if (x >= 0x7FFF_FFFF && x <= 0x8000_0001) result += 8;
                    return result;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Longs(long x)
                {
                    var result = 0;
                    if (x >= 0 && x <= 5_000_000_000) result += 1;
                    if (x < -5_000_000_000 || x > 10) result += 2;
                    if (x > long.MinValue && x < long.MaxValue) result += 4;
                    if (x >= -10 && x <= -2) result += 8;
                    return result;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int UnsignedLongs(ulong x)
                {
                    var result = 0;
                    if (x >= 10 && x <= 5_000_000_000) result += 1;
                    if (x < 1 || x > ulong.MaxValue - 2) result += 2;
                    if (x >= long.MaxValue && x <= 0x8000_0000_0000_0001) result += 4;
                    if (x >= 0xFFFF_FFFF && x <= 0x1_0000_0000) result += 8;
                    return result;
                }

                // Two comparisons that are no range of one value.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Unjoined(int x, long y)
                {
                    var result = 0;
                    if (x >= 10 && x <= 10) result += 1;
                    if (x > 10 && x < 10) result += 2;
                    if (x > 10 || x < 11) result += 4;
                    if (x > 10 && x > 47) result += 8;
                    if (x >= 10 && y <= 200) result += 16;
                    if (x >= 10 && (uint)x <= 0x8000_0001) result += 32;
                    if (x < 10 && x > 200) result += 64;
                    if (x > 9 || x > -20) result += 128;
                    return result;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Values(int x)
                {
                    var inside = x >= 48 && x <= 57;
                    var outside = x < 48 || x > 57;
                    var both = (x >= 65) & (x <= 90);
                    var either = (x < 65) | (x > 90);
                    return (inside ? 1 : 0) + (outside ? 2 : 0) + (both ? 4 : 0) + (either ? 8 : 0) + (InRange(x) ? 16 : 0) +
                        (OutOfRange(x) ? 32 : 0) + (x >= 97 && x <= 122 ? x - 32 : x);
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static bool InRange(int x) => x >= -20 && x <= 20;

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static bool OutOfRange(int x) => x < -20 || x > 20;

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Scan(char first)
                {
                    var text = first + "4096x7";
                    var (value, digits) = (0, 0);
                    foreach (var c in text)
                    {
                        if (c < '0' || c > '9') continue;
                        value = value * 10 + (c - '0');
                        digits++;
                    }
                    var at = 1;
                    while (at < text.Length && text[at] >= '0' && text[at] <= '9') at++;
                    var bytes = new byte[40];
                    for (var i = 0; i < bytes.Length; i++) bytes[i] = (byte)(i * 7 + first);
                    var letters = 0;
                    for (var i = 0; i < bytes.Length; i++) if (bytes[i] >= 65 && bytes[i] <= 90) letters++;
                    return value * 100 + digits * 10 + at + letters * 1000;
                }
            }
            """;
}
