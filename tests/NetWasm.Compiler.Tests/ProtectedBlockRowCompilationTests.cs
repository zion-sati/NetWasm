// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Globalization;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// Rows of protected blocks that each may go on past the next one, as `goto` writes them, at a method's top level, in
// loops and in trys: they run as on desktop, no method needs the layout through dispatchers, and every further statement
// adds the same code. Each used to double the code of the ones before it.
public sealed class ProtectedBlockRowCompilationTests
{
    private const string EntryType = "ProtectedBlockRows.EntryPoint";
    private const int Rows = 30;

    [Theory]
    [InlineData(FinalWasmOptimization.O0, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm64)]
    [InlineData(FinalWasmOptimization.Oz, WasmTarget.Wasm32)]
    public void TheyRunAsOnDesktopAndGrowWithTheirStatements(FinalWasmOptimization preset, WasmTarget target)
    {
        using var assets = TestAssets.Create();

        var few = Run(assets, 4, preset, target);
        var many = Run(assets, 12, preset, target);

        // A few hundred on average; where the code doubled it was nine thousand.
        Assert.InRange((many - few) / (8.0 * Rows), 1, 1500);
    }

    private static int Run(TestAssets assets, int statements, FinalWasmOptimization preset, WasmTarget target)
    {
        var source = Source(statements);
        var name = $"ProtectedBlockRows{statements}";
        var expected = InProcessDesktopResults.Of(source, $"{name}Desktop", EntryType);
        var trace = Path.Combine(assets.Directory, $"{name}.trace");
        var compilation = NetWasmCompiler.Compile(CompilerTestSupport.CreateReactorOptions(
            assets, assets.CompileOptimizedSource(name, source), EntryType, "Print", target) with
        {
            Optimization = preset,
            DiagnosticTracePath = trace,
        });
        var actual = CompilerTestSupport.ExecuteWithStandardWasiNodeCapturingOutput(
                compilation.ApplicationModule, assets.Directory, 0, target, compilation.StaticDataEnd)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(static line => int.Parse(line, CultureInfo.InvariantCulture))
            .ToArray();

        Assert.True(expected.Distinct().Count() > 50, "The rows hardly differ.");
        Assert.Equal(expected, actual);
        Assert.DoesNotContain("no layout in place", File.ReadAllText(trace), StringComparison.Ordinal);
        return compilation.ApplicationModule.Length;
    }

    private static string Source(int statements)
    {
        string[] kinds = ["Returned", "Caught", "Finally", "Filtered", "Nested", "Looped"];
        string[] places = ["Plain", "Loop", "Try", "LoopInTry", "TryInLoop"];
        var names = (from kind in kinds from place in places select (Kind: kind, Place: place)).ToArray();
        Assert.Equal(Rows, names.Length);
        return $$"""
            using System;
            using System.Collections.Generic;
            using System.Linq;
            using System.Runtime.CompilerServices;

            namespace ProtectedBlockRows;

            public static class EntryPoint
            {
                private static int s_closed;

                private static readonly Func<int[], int>[] Rows = [{{string.Join(", ", names.Select(row => row.Kind + row.Place))}}];

                public static int[] Results()
                {
                    var results = new List<int>();
                    int[][] lists = [[.. Enumerable.Range(0, 48)], .. Enumerable.Range(0, 33).Select(value => new[] { value, value + 3 })];
                    foreach (var row in Rows)
                    foreach (var list in lists)
                    {
                        s_closed = 0;
                        try { results.Add(row(list)); }
                        catch (Exception error) { results.Add(error is InvalidOperationException ? -1 : -2); }
                        results.Add(s_closed);
                    }
                    return results.ToArray();
                }

                public static int Print(int input)
                {
                    foreach (var result in Results()) Console.WriteLine(result);
                    return 0;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void Risk(int value)
                {
                    if (value % 5 == 0) throw new InvalidOperationException();
                    if (value == 63) throw new NotSupportedException();
                }

            {{string.Join("\n", names.Select(row => Method(row.Kind, row.Place, statements)))}}
            }
            """;
    }

    private static string Method(string kind, string place, int statements)
    {
        var row = string.Join("\n", Enumerable.Range(0, statements).Select(index => Statement(kind, index, statements)));
        var body = $"{row}\nL{statements}: sum += 7;";
        body = place switch
        {
            "Try" or "TryInLoop" => $"try {{ {body} }} catch (NotSupportedException) {{ sum += 1000; }}",
            _ => body,
        };
        body = place is "Plain" or "Try"
            ? $"var x = list[0]; {body}"
            : $"foreach (var item in list) {{ var x = item; {body} }}";
        body = place == "LoopInTry" ? $"try {{ {body} }} finally {{ s_closed += 100; }}" : body;
        return $"private static int {kind}{place}(int[] list) {{ var sum = 1; {body} return sum; }}";
    }

    // Statement k goes on at the next one, at the one after that, or out of the method.
    private static string Statement(string kind, int k, int statements)
    {
        var skip = $"goto L{Math.Min(k + 2, statements)};";
        var ways = $"Risk(x + {k}); if (x == {k + 29}) return sum; if (x % 7 == {k % 7}) {skip} sum += x;";
        return $"L{k}: " + kind switch
        {
            "Returned" => $"try {{ {ways} }} catch (InvalidOperationException) {{ sum += {k}; }}",
            "Caught" => $"try {{ Risk(x + {k}); sum += x; }} catch (InvalidOperationException) {{ s_closed++; {skip} }}",
            "Finally" => $"try {{ if (x == {k + 29}) return sum; if (x % 7 == {k % 7}) {skip} sum += x; }} " +
                $"finally {{ if (x == {k + 1}) s_closed++; else sum += 2; }}",
            "Filtered" => $"try {{ {ways} }} catch (InvalidOperationException) when (x > 2 && (x % 2 == 0 || sum % 3 != 1)) {{ sum += {k}; }}",
            "Nested" => $"try {{ try {{ {ways} }} finally {{ s_closed++; }} }} catch (InvalidOperationException) {{ sum -= {k}; }}",
            _ => $"for (var n = 0; n < 3; n++) {{ try {{ Risk(x + n + {k}); if (n == 2 && x % 7 == {k % 7}) {skip} sum += n; }} " +
                $"catch (InvalidOperationException) {{ sum ^= {k}; }} }}",
        } + $" sum ^= {k};";
    }
}
