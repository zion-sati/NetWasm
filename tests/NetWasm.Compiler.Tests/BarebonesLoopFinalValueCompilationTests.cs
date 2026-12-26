// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// A barebones module computes what a counted loop adds up instead of running it: each export returns what C#'s own loop
// returns, or what the sum is by its formula for counts no test could run, at each of nwc's own modes and on both targets.
public sealed class BarebonesLoopFinalValueCompilationTests
{
    private const string Program = """
        using System.Runtime.InteropServices;

        public struct Point { public int X; public int Y; }

        public static class Entry
        {
            private static Point Plus(Point left, Point right) => new Point { X = left.X + right.X, Y = left.Y + right.Y };

            [UnmanagedCallersOnly(EntryPoint = "points")]
            public static int Points(int count)
            {
                Point total = default;
                for (int i = 0; i < count; i++) total = Plus(total, new Point { X = i, Y = i * 2 });
                return total.X + total.Y;
            }

            [UnmanagedCallersOnly(EntryPoint = "between")]
            public static int Between(int from, int to)
            {
                int sum = 0;
                for (int i = from; i < to; i++) sum += 3 * i - to;
                return sum;
            }

            [UnmanagedCallersOnly(EntryPoint = "down")]
            public static int Down(int from, int to)
            {
                int sum = from;
                int i = from;
                while (i > to) { sum -= i; i--; }
                return sum * 31 + i;
            }

            [UnmanagedCallersOnly(EntryPoint = "unsigned")]
            public static uint Unsigned(uint count)
            {
                uint sum = 0;
                for (uint i = 0; i < count; i++) sum += i;
                return sum;
            }

            [UnmanagedCallersOnly(EntryPoint = "until")]
            public static int Until(int from, int to)
            {
                int sum = 0;
                for (int i = from; i != to; i++) sum += i;
                return sum;
            }

            [UnmanagedCallersOnly(EntryPoint = "checked")]
            public static int Checked(int count)
            {
                int sum = 0;
                for (int i = 0; i < count; i++) sum = checked(sum + i);
                return sum;
            }

            [UnmanagedCallersOnly(EntryPoint = "bytes")]
            public static int Bytes(int count)
            {
                byte sum = 0;
                for (int i = 0; i < count; i++) sum += 7;
                return sum;
            }
        }
        """;

    [Theory]
    [InlineData(FinalWasmOptimization.None, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O0, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.Oz, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.Oz, WasmTarget.Wasm64)]
    public void ExportsReturnWhatTheLoopsAddUp(FinalWasmOptimization optimization, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var library = assets.CompileSourceWithoutCoreLib("NetWasm.CoreLib",
            File.ReadAllText(Path.Combine(assets.Root, "src", "NetWasm.Barebones", "System.cs")));
        var compiled = BarebonesModule.Compile(
            assets.CompileSourceWithoutCoreLib("BarebonesLoops", Program, library), [library], optimization, target);
        // Counts only a computed sum finishes in a test's time.
        var computed = optimization is FinalWasmOptimization.O3 or FinalWasmOptimization.Oz;
        var cases = new List<(object[] Call, string Expected)>();
        foreach (var count in new[] { int.MinValue, -1, 0, 1, 2, 5, 65536, 100000 })
        {
            cases.Add((["points", count], $"{Wrapped(3 * Triangle(0, count))}"));
            cases.Add((["between", -7, count], $"{Wrapped(3 * Triangle(-7, count) - (Int128)count * Math.Max(0, count + 7L))}"));
            cases.Add((["down", 4, Math.Max(count, -100) * -1], Down(4, Math.Max(count, -100) * -1)));
            cases.Add((["bytes", count], $"{(byte)(7 * Math.Max(count, 0))}"));
        }
        cases.Add((["until", -3, 9], $"{Triangle(-3, 9)}"));
        cases.Add((["until", 9, 9], "0"));
        cases.Add((["checked", 65536], "2147450880"));
        cases.Add((["checked", 65537], "trap"));
        if (computed)
        {
            cases.Add((["points", int.MaxValue], $"{Wrapped(3 * Triangle(0, int.MaxValue))}"));
            cases.Add((["between", int.MinValue, int.MaxValue],
                $"{Wrapped(3 * Triangle(int.MinValue, int.MaxValue) - (Int128)int.MaxValue * uint.MaxValue)}"));
            cases.Add((["unsigned", -1], $"{Wrapped(Triangle(0, uint.MaxValue))}"));
            cases.Add((["until", 1, 0], $"{Wrapped(Triangle(1, 1L + uint.MaxValue))}"));
        }

        var results = BarebonesModule.Call(compiled, assets.Directory, [.. cases.Select(static value => value.Call)]).Results;

        Assert.Equal(cases.Select(static value => $"{string.Join(' ', value.Call)} = {value.Expected}"),
            cases.Zip(results, static (value, result) => $"{string.Join(' ', value.Call)} = {result}"));
    }

    // from + (from + 1) + ... + (to - 1), or 0 when there is none.
    private static Int128 Triangle(long from, long to) => to <= from ? 0 : ((Int128)to * (to - 1) - (Int128)from * (from - 1)) / 2;

    private static int Wrapped(Int128 value) => unchecked((int)(long)value);

    private static string Down(int from, int to)
    {
        var sum = from;
        var at = from;
        while (at > to) sum -= at--;
        return $"{unchecked(sum * 31 + at)}";
    }
}
