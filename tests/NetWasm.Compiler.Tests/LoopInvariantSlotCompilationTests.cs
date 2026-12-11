// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// The optimizing presets copy a loop behind a test of the locals, arguments and this it never changes (a sparse product's
// arrays, a jagged product's, a span's target byte, a struct's fields, a node read on one iteration, a comparer it
// calls), so the copy's accesses of them check nothing. Each case also runs with one of them null, where the loop as
// written throws NullReferenceException where desktop .NET does, after what the iterations before did, and with a loop
// that runs no iteration, which throws nothing. The expected results are desktop .NET 11's.
public sealed class LoopInvariantSlotCompilationTests
{
    private const string Source = """
        using System;
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;

        public sealed class Node
        {
            public int Value;

            public Node(int value) => Value = value;
        }

        public struct Tally
        {
            public int Total;
            public int Count;

            // this is an address the loop never changes.
            [MethodImpl(MethodImplOptions.NoInlining)]
            public void AddAll(int[] values, int count)
            {
                for (var i = 0; i < count; i++)
                {
                    Total += values[i];
                    Count++;
                }
            }
        }

        public static class EntryPoint
        {
            private static int s_steps;

            // SciMark's sparse product: every array is an argument the nest never stores.
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Sparse(double[] y, double[] val, int[] row, int[] col, double[] x, int reps)
            {
                var m = row.Length - 1;
                for (var rep = 0; rep < reps; rep++)
                {
                    for (var r = 0; r < m; r++)
                    {
                        var sum = 0.0;
                        var from = row[r];
                        var to = row[r + 1];
                        for (var i = from; i < to; i++) sum += x[col[i]] * val[i];
                        y[r] = sum;
                    }
                }
            }

            // A jagged product after a setup loop that stores, so a failed test cannot start the method over.
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Product(int[][] a, int[][] b, int[][] c, int n)
            {
                for (var i = 0; i < n; i++)
                {
                    for (var j = 0; j < n; j++)
                    {
                        a[i][j] = i + j;
                        b[i][j] = i - j;
                        c[i][j] = 0;
                    }
                }
                for (var j = 0; j < n; j++)
                {
                    for (var k = 0; k < n; k++)
                    {
                        for (var l = 0; l < n; l++) c[j][k] += a[j][l] * b[l][k];
                    }
                }
                var hash = 0;
                for (var j = 0; j < n; j++)
                {
                    for (var k = 0; k < n; k++) hash = hash * 31 + c[j][k];
                }
                return hash;
            }

            // IndexerBench's SameIndex2: b is an address the loop writes through on every iteration.
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int SameIndex(Span<byte> data, ref byte b, int start, int end)
            {
                byte x = 0;
                byte y = 0;
                for (var i = start; i < end; i++)
                {
                    x ^= data[i];
                    b = 1;
                    y ^= data[i];
                    s_steps++;
                }
                return x + y * 256;
            }

            // A node read where the loop reaches it, and a local stored again past the loop.
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Sometimes(Node? node, int n, int at)
            {
                var current = node;
                var total = 0;
                for (var i = 0; i < n; i++)
                {
                    s_steps++;
                    total = total * 3 + i;
                    if (i == at) total += current!.Value;
                }
                current = new Node(total);
                for (var i = 0; i < n; i++) total += current.Value & 7;
                return total;
            }

            // A comparer the loop calls through.
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Smallest(int[] values, IComparer<int> comparer)
            {
                var best = values[0];
                for (var i = 1; i < values.Length; i++)
                {
                    if (comparer.Compare(values[i], best) < 0) best = values[i];
                }
                return best;
            }

            private static int Hash(int hash, double[] values)
            {
                foreach (var value in values) hash = hash * 31 + (int)(value * 4);
                return hash;
            }

            public static int Run(int input)
            {
                s_steps = 0;
                var hash = 17;

                // Rows 0 and 2 are empty; the rest hold two or three entries.
                var n = 6 + (input & 3);
                var row = new int[n + 1];
                var entries = new List<int>();
                for (var r = 0; r < n; r++)
                {
                    row[r] = entries.Count;
                    if (r is 0 or 2) continue;
                    for (var e = 0; e < 2 + (r + input) % 2; e++) entries.Add((r * 7 + e * 3 + input) % n);
                }
                row[n] = entries.Count;
                var col = entries.ToArray();
                var val = new double[col.Length];
                for (var i = 0; i < val.Length; i++) val[i] = (i * 13 + input) % 9 - 4;
                var x = new double[n];
                for (var i = 0; i < n; i++) x[i] = (i * 5 + input) % 7 + 0.5;
                var y = new double[n];
                Sparse(y, val, row, col, x, 2);
                hash = Hash(hash, y);
                // With no entries the product never reads x.
                var empty = new int[n + 1];
                var y2 = new double[n];
                Sparse(y2, val, empty, col, null!, 1);
                hash = Hash(hash, y2);
                // Row 0 is empty, so y[0] is written before row 1 reads the missing x.
                var y3 = new double[n];
                y3[0] = 9;
                try
                {
                    Sparse(y3, val, row, col, null!, 1);
                    hash = hash * 31 + 1;
                }
                catch (NullReferenceException)
                {
                    hash = Hash(hash * 31 + 2, y3);
                }

                var size = 3 + (input & 3);
                int[][] Square()
                {
                    var rows = new int[size][];
                    for (var i = 0; i < size; i++) rows[i] = new int[size];
                    return rows;
                }
                var a = Square();
                var b = Square();
                var c = Square();
                hash = hash * 31 + Product(a, b, c, size);
                // The setup loop writes a[0][0] before it reaches the missing b.
                var a2 = Square();
                a2[0][0] = 99;
                try
                {
                    hash = hash * 31 + Product(a2, null!, c, size);
                }
                catch (NullReferenceException)
                {
                    hash = hash * 31 + a2[0][0] + 1000;
                }
                hash = hash * 31 + Product(a, b, c, 0);

                var data = new byte[16 + (input & 15)];
                for (var i = 0; i < data.Length; i++) data[i] = (byte)(i * 29 + input);
                byte target = 0;
                hash = hash * 31 + SameIndex(data, ref target, 1, data.Length) + target;
                hash = hash * 31 + SameIndex(data, ref Unsafe.NullRef<byte>(), 3, 3);
                var before = s_steps;
                try
                {
                    hash = hash * 31 + SameIndex(data, ref Unsafe.NullRef<byte>(), 2, 6);
                }
                catch (NullReferenceException)
                {
                    hash = hash * 31 + s_steps - before + 500;
                }

                var values = new int[8];
                for (var i = 0; i < values.Length; i++) values[i] = (i * 37 + input) % 23 - 11;
                var tally = new Tally();
                tally.AddAll(values, 5 + (input & 3));
                hash = hash * 31 + tally.Total * 16 + tally.Count;
                Unsafe.NullRef<Tally>().AddAll(values, 0);
                try
                {
                    Unsafe.NullRef<Tally>().AddAll(values, 3);
                    hash = hash * 31 + 1;
                }
                catch (NullReferenceException)
                {
                    hash = hash * 31 + 2;
                }

                hash = hash * 31 + Sometimes(new Node(input), 6, 2);
                hash = hash * 31 + Sometimes(null, 4, 9);
                before = s_steps;
                try
                {
                    hash = hash * 31 + Sometimes(null, 6, 3);
                }
                catch (NullReferenceException)
                {
                    hash = hash * 31 + s_steps - before + 700;
                }

                hash = hash * 31 + Smallest(values, Comparer<int>.Default);
                hash = hash * 31 + Smallest([input], null!);
                try
                {
                    hash = hash * 31 + Smallest(values, null!);
                }
                catch (NullReferenceException)
                {
                    hash = hash * 31 + 3;
                }
                return hash;
            }
        }
        """;

    public static TheoryData<WasmTarget, FinalWasmOptimization> Builds() => new()
    {
        { WasmTarget.Wasm32, FinalWasmOptimization.O3 },
        { WasmTarget.Wasm64, FinalWasmOptimization.O3 },
        { WasmTarget.Wasm32, FinalWasmOptimization.Oz },
        { WasmTarget.Wasm64, FinalWasmOptimization.Oz },
        { WasmTarget.Wasm32, FinalWasmOptimization.O0 },
        { WasmTarget.Wasm64, FinalWasmOptimization.O0 },
    };

    // Desktop .NET 11.0.0's results.
    private static readonly (int Input, int Expected)[] Cases =
        [(0, 144558986), (1, 969694112), (2, 1936073549), (3, 1655846769), (5, -493040850), (77, -287801931), (255, 1892056472),
            (-3, 1608322018), (40000, 1640894549)];

    // Functions whose inner loops access only arguments, locals or this they never change: a sparse product's columns,
    // values and vector, a span's target byte, a struct's fields. Each is copied behind a test of them, so one loop of
    // each checks nothing at the optimizing presets; at O0 every loop checks.
    private static readonly string[] Versioned = ["$EntryPoint::Sparse", "$EntryPoint::SameIndex", "$Tally::AddAll"];

    [Theory]
    [MemberData(nameof(Builds))]
    public void LoopsOverSlotsTheyLeaveAloneMatchDesktop(WasmTarget target, FinalWasmOptimization preset)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource($"LoopInvariantSlot_{target}_{preset}", Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Target: target, Optimization: preset));

        foreach (var (input, expected) in Cases)
        {
            Assert.Equal(expected,
                ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, input, target, result.StaticDataEnd));
        }
        var functions = Functions(result, assets);
        foreach (var name in Versioned)
        {
            var loops = Loops(functions[name]);
            Assert.NotEmpty(loops);
            if (preset == FinalWasmOptimization.O0) Assert.All(loops, static loop => Assert.Matches(NullChecks(), loop));
            else Assert.True(loops.Any(static loop => !NullChecks().IsMatch(loop)), $"every loop of {name} checks");
        }
    }

    // An installer's table comes from a parser that always makes one, so no caller passes null and the constant argument
    // reducer decides the installer's `table == null` test. The installer's loops still read the table, which is then
    // proven non-null from the method's start: optimizing the reduced body again copies nothing, where before each copy's
    // test was decided in turn and the method grew each time. The expected results are desktop .NET 11's.
    private const string ReducedSource = """
        using System;

        public interface IRegistrar { void Register(int id, ReadOnlySpan<char> text); }
        public sealed class Registrar : IRegistrar
        {
            public int Sum;
            public void Register(int id, ReadOnlySpan<char> text) => Sum = Sum * 31 + id + text.Length;
        }
        public sealed class Table
        {
            private readonly int[] _ids;
            private readonly string _text;
            public Table(int count, string text)
            {
                _ids = new int[count];
                for (var i = 0; i < count; i++) _ids[i] = i + 1;
                _text = text;
            }
            public int Count => _ids.Length;
            public int Id(int index) => _ids[index];
            public ReadOnlySpan<char> Text(int index, int field, out bool present)
            {
                present = _text.Length > field;
                return _text.AsSpan(0, 1 + index % _text.Length);
            }
        }
        public interface IParser { Table Parse(int count); }
        public sealed class Parser : IParser
        {
            public Table Parse(int count)
            {
                if (count < 0) throw new FormatException("negative");
                return new Table(count, "frame");
            }
        }
        public interface IInstaller { void Install(Table table); }
        public sealed class Installer(IRegistrar registrar) : IInstaller
        {
            private readonly IRegistrar _registrar = registrar ?? throw new ArgumentNullException();
            public void Install(Table table)
            {
                if (table == null) throw new ArgumentNullException();
                for (var entry = 0; entry < table.Count; entry++)
                {
                    if (table.Id(entry) == 0 || table.Text(entry, 0, out var present).IsEmpty || !present)
                        throw new FormatException("a frame has no text");
                }
                for (var entry = 0; entry < table.Count; entry++) _registrar.Register(table.Id(entry), table.Text(entry, 0, out _));
            }
        }
        public sealed class NameInstaller : IInstaller
        {
            public int Named;
            public void Install(Table table)
            {
                if (table == null) throw new ArgumentNullException();
                for (var entry = 0; entry < table.Count; entry++)
                {
                    table.Text(entry, 0, out var named);
                    table.Text(entry, 3, out var displayed);
                    if (!named || !displayed) throw new FormatException("a type has no name");
                }
                Named += table.Count;
            }
        }
        public sealed class Loader(IParser parser, IInstaller installer)
        {
            private readonly IParser _parser = parser ?? throw new ArgumentNullException();
            private readonly IInstaller _installer = installer ?? throw new ArgumentNullException();
            public int Skipped;
            public void Load(int count)
            {
                try { _installer.Install(_parser.Parse(count)); }
                catch (Exception) { Skipped++; }
            }
        }
        public static class EntryPoint
        {
            public static int Run(int input)
            {
                var registrar = new Registrar();
                var names = new NameInstaller();
                var parser = new Parser();
                var methods = new Loader(parser, new Installer(registrar));
                var types = new Loader(parser, names);
                methods.Load(input & 7);
                types.Load((input >> 3) & 7);
                methods.Load(-1);
                return registrar.Sum * 7 + names.Named * 3 + methods.Skipped + types.Skipped;
            }
        }
        """;

    public static TheoryData<WasmTarget, FinalWasmOptimization> OptimizingBuilds() => new()
    {
        { WasmTarget.Wasm32, FinalWasmOptimization.O3 },
        { WasmTarget.Wasm64, FinalWasmOptimization.O3 },
        { WasmTarget.Wasm32, FinalWasmOptimization.Oz },
        { WasmTarget.Wasm64, FinalWasmOptimization.Oz },
    };

    [Theory]
    [MemberData(nameof(OptimizingBuilds))]
    public void AnArgumentWhoseNullTestTheReducerDecidedStaysProvenAndItsLoopsAreNotCopied(
        WasmTarget target, FinalWasmOptimization preset)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource($"LoopInvariantSlotReduced_{target}_{preset}", ReducedSource);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Target: target, Optimization: preset));

        foreach (var (input, expected) in new[] { (0, 1), (13, 13805614), (63, 382290926), (-1, 382290926) })
        {
            Assert.Equal(expected,
                ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, input, target, result.StaticDataEnd));
        }
        var installs = result.Program.Methods.Values
            .Where(static method => method.Method.DeclaringType.FullName == "Installer" && method.Method.Definition.Name == "Install")
            .ToArray();
        var install = Assert.Single(installs).Body;
        // Without the record, each optimization copied the loops behind a test the reducer then decided, which left the
        // loops as written unreachable, as nops: 40,706 instructions here (40,187 nops) against 108.
        Assert.InRange(install.Instructions.Length, 1, 1000);
        // Its two loops as written, each with one branch back.
        Assert.Equal(2, install.Instructions.Count(static instruction =>
            instruction.Operand is CilOperand.BranchTarget { Offset: var target } && target <= instruction.Offset));
        Assert.Contains(1, install.NonNullArguments);
    }

    // The printed functions by name; a loop twin's, which repeats its method's name, by index.
    private static Dictionary<string, string> Functions(CompilationResult result, TestAssets assets)
    {
        var module = Path.Combine(assets.Directory, "application.wasm");
        File.WriteAllBytes(module, result.ApplicationModule);
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        var printed = services.GetRequiredService<IWasmTools>().Run("print", module);
        Assert.True(printed.ExitCode == 0, printed.StandardError);
        return Regex.Split(printed.StandardOutput, @"\n\s*\(func ")
            .Skip(1)
            .ToDictionary(static function => function[..function.IndexOfAny([' ', '\n'])], StringComparer.Ordinal);
    }

    // A null check: an eqz of the reference or address, an if, and the NullReferenceException throw (kind 1, an i64 on
    // wasm64); a throw's own test of its exception, which then throws it, is not one.
    private static Regex NullChecks() => new(
        @"i(32|64)\.eqz\s+if ;; label = @\d+\s+i(32|64)\.const 1\s+call \$managed\.throw\s+unreachable\s+end(?!\s+local\.get \d+\s+call \$managed\.throw)");

    // The text of each loop of a printed function, nested ones too: the printer indents a construct's body past its
    // opening line, so a loop runs until a line indented no further than its own.
    private static List<string> Loops(string function)
    {
        var lines = function.Split('\n');
        var loops = new List<string>();
        for (var index = 0; index < lines.Length; index++)
        {
            if (!lines[index].TrimStart().StartsWith("loop", StringComparison.Ordinal)) continue;
            var indent = Indent(lines[index]);
            var end = index + 1;
            while (end < lines.Length && (lines[end].Trim().Length == 0 || Indent(lines[end]) > indent)) end++;
            loops.Add(string.Join('\n', lines[index..end]));
        }
        return loops;

        static int Indent(string line) => line.Length - line.TrimStart().Length;
    }
}
