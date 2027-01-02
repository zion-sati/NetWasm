// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests;

// Shape only ever holds a Square, which the compiler finds out after it left out the code for Kind.None: it then names
// Square.Area and copies its code into Turn as it was written, with the call of Report.Missing. By then the program was
// changed for never running Missing, in a different way for each program here. The copy is left out too; each of these failed
// to compile before.
public sealed class CutCodeBackCompilationTests
{
    public static TheoryData<string, WasmTarget, FinalWasmOptimization> Programs()
    {
        var data = new TheoryData<string, WasmTarget, FinalWasmOptimization>();
        foreach (var name in Sources.Keys)
        {
            data.Add(name, WasmTarget.Wasm32, FinalWasmOptimization.O1);
            data.Add(name, WasmTarget.Wasm32, FinalWasmOptimization.O3);
            data.Add(name, WasmTarget.Wasm32, FinalWasmOptimization.Oz);
            data.Add(name, WasmTarget.Wasm64, FinalWasmOptimization.O3);
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(Programs))]
    public void ACopyOfCodeThatWasLeftOutIsLeftOutToo(string name, WasmTarget target, FinalWasmOptimization optimization)
    {
        var (source, cuts, five, four) = Sources[name];
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("CutCodeBackFixture", source);
        var trace = Path.Combine(assets.Directory, "trace.jsonl");
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: target,
            DiagnosticTracePath: trace, Optimization: optimization));

        // The audit run leaves nothing out.
        Assert.Equal(NetWasmCompiler.AuditsValueSets ? 0 : cuts, File.ReadLines(Path.Combine(trace + ".passes", "compiler.log.jsonl"))
            .Count(static line => line.Contains("repeated cut", StringComparison.Ordinal)));

        Assert.Equal(five, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 5, target, result.StaticDataEnd));
        Assert.Equal(four, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 4, target, result.StaticDataEnd));
    }

    // Every entry was made with known set, so its constructor was specialized for that.
    private const string ConstantArgument = """
        public sealed class Entry
        {
            public readonly int Total;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public Entry(int x, bool known) => Total = known ? x * 3 + 7 : (x ^ 5) - 9;
        }

        public static class Report
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Missing(int x) => new Entry(x, false).Total + 1;

            public static int Live(int x) => new Entry(x, true).Total;
        }
        """;

    // Nothing asked whether a lock was held, so the locks stopped recording it.
    private const string MonitorOwnership = """
        public static class Report
        {
            private static readonly object Gate = new();

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Missing(int x) => Monitor.IsEntered(Gate) ? x : 1;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Live(int x) { lock (Gate) { return x * 7; } }
        }
        """;

    // Nothing made Rare's Type object, so the test for it went.
    private const string TypeComparison = """
        public sealed class Rare { }

        public static class Report
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Missing(int x) => Size(typeof(Rare), x, 4);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Size(Type type, int x, int scale) =>
                type == typeof(Rare) ? x * 11 : type == typeof(Report) ? x * scale : x - scale;

            public static int Live(int x) => Size(new Holder().GetType(), x, 4) + Size(typeof(Report), x, 4);
        }
        """;

    // No expression tree ran a struct's member, so a copy of a struct that only guards against its changes went.
    private const string StructChange = """
        public struct Point { public int X; public int Move(int by) => X += by; }

        public sealed class Box { public int Y; public int Take(Point point) => Y + point.X; }

        public static class Report
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Missing(int x)
            {
                Expression<Func<Point, int>> moved = p => p.Move(3);
                return moved.Compile()(new Point { X = x });
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Live(int x)
            {
                Expression<Func<Box, Point, int>> taken = (box, point) => box.Take(point);
                return taken.Compile()(new Box { Y = x }, new Point { X = 3 });
            }
        }
        """;

    // First's tool only ever is a Saw, which Make's own constant argument tells: a second copy, in another method, that the same round leaves out.
    private const string TwoCopies = """
        public sealed class Entry
        {
            public readonly int Total;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public Entry(int x, bool known) => Total = known ? x * 3 + 7 : (x ^ 5) - 9;
        }

        public static class Report
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Missing(int x) => new Entry(x, false).Total + 1;

            public static int Live(int x) => new Entry(x, true).Total + Tools.Live(x);
        }

        public interface ITool { int Use(Kind kind, int x); }

        public sealed class Saw : ITool
        {
            private readonly int _teeth;

            public Saw(int teeth) => _teeth = teeth;

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public int Use(Kind kind, int x)
            {
                var teeth = _teeth;
                if (kind == Kind.None) return Report.Missing(teeth);
                return teeth * x - (int)kind;
            }
        }

        public sealed class Drill : ITool
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            public int Use(Kind kind, int x) => x * 5 - (int)kind;
        }

        public sealed class Shed { public ITool Tool; public ITool Any; }

        public static class Tools
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static ITool Make(int kind, int x) => kind == 7 ? new Saw(x) : new Drill();

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Kind Of(int n) => (n & 1) != 0 ? Kind.Text : Kind.Number;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Fill(Shed shed, int x)
            {
                shed.Tool = Make(7, x);
                shed.Any = (x & 1) != 0 ? new Drill() : new Saw(x);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int First(Shed shed, int x) => shed.Tool.Use(Of(x), x);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Second(Shed shed, int x) => shed.Any.Use(Of(x), x);

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Live(int x)
            {
                var shed = new Shed();
                Fill(shed, x);
                return First(shed, x) + Second(shed, x + 1);
            }
        }
        """;

    private const string Shapes = """
        using System;
        using System.Linq.Expressions;
        using System.Runtime.CompilerServices;
        using System.Threading;

        public enum Kind { None, Text, Number }

        public interface IShape { int Area(Kind kind, int x); }

        public sealed class Square : IShape
        {
            private readonly int _side;

            public Square(int side) => _side = side;

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public int Area(Kind kind, int x)
            {
                var side = _side;
                if (kind == Kind.None) return Report.Missing(side);
                return side * x + (int)kind;
            }
        }

        public sealed class Circle : IShape
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            public int Area(Kind kind, int x) => x * 3 - (int)kind;
        }

        public sealed class Holder { public IShape Shape; public IShape Other; }

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Kind Of(int n) => (n & 1) != 0 ? Kind.Text : Kind.Number;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Turn(Holder holder, int x) => holder.Shape.Area(Of(x), x);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Other(Holder holder, int x) => holder.Other.Area(Of(x), x);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Fill(Holder holder, int x)
            {
                holder.Shape = new Square(x);
                holder.Other = (x & 1) != 0 ? new Circle() : new Square(x + 1);
            }

            public static int Run(int input)
            {
                var holder = new Holder();
                Fill(holder, input);
                return Turn(holder, input) * 100000 + Other(holder, input + 1) * 1000 + Report.Live(input);
            }
        }

        """;

    // How often the cut repeats, and what Run(5) and Run(4) give on desktop .NET.
    private static readonly Dictionary<string, (string Source, int Cuts, int Five, int Four)> Sources = new(StringComparer.Ordinal)
    {
        ["a constant argument"] = (Shapes + ConstantArgument, 1, 2616022, 1826019),
        ["a lock's owner"] = (Shapes + MonitorOwnership, 1, 2616035, 1826028),
        ["a type comparison"] = (Shapes + TypeComparison, 1, 2616021, 1826016),
        ["a changed struct"] = (Shapes + StructChange, 1, 2616008, 1826007),
        ["two copies, left out together"] = (Shapes + TwoCopies, 1, 2616074, 1826052),
    };
}
