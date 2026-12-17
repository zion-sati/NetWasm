// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Globalization;
using System.Runtime.ExceptionServices;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// A host without threads, as a browser is, compiles on its calling thread (LargeStackCompilationDecorator), and the
// browser compiler's calling thread runs on the engine's stack. A switch through a table nests a labeled block per
// distinct target, so a pass that recursed once per nesting level ran WebKit out of stack on a 200-case switch and
// Chromium on an 800-case one. No pass recurses per level of such a nest now, so a compile needs no more stack for
// thousands of cases than for a few: these compile on a quarter-megabyte thread, a quarter of V8's default stack
// (984 KB), and run as on desktop .NET. A pass that recurses per level again overflows the thread and fails the test run loudly.
public sealed class BrowserHostDeepNestingCompilationTests
{
    private const int StackSize = 256 * 1024;

    [Theory]
    [InlineData(2000, false, WasmTarget.Wasm32)]
    [InlineData(2000, true, WasmTarget.Wasm32)]
    [InlineData(2000, true, WasmTarget.Wasm64)]
    [InlineData(20000, false, WasmTarget.Wasm32)]
    public void ASwitchOfThousandsOfDistinctTargetsCompilesOnASmallStack(int cases, bool optimize, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var name = $"BrowserDeepSwitch{cases}_{optimize}_{target}";
        var assembly = optimize
            ? assets.CompileOptimizedSource(name, SwitchSource(cases))
            : assets.CompileSource(name, SwitchSource(cases));

        var result = CompileAsTheBrowserDoes(new CompilerOptions(
            assembly, [assets.CoreLib], "DeepSwitchFixture.EntryPoint", "Run", [],
            Target: target, Optimization: optimize ? FinalWasmOptimization.Oz : FinalWasmOptimization.O0));

        Assert.Equal(ExpectedSwitch(cases),
            ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, cases, target, result.StaticDataEnd));
    }

    // The same switch inside a loop, inside a try whose finally counts, with a nested switch in one case: the nests
    // sit inside other structure, and other structure inside them.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ASwitchNestedInLoopsAndProtectedRegionsCompilesOnASmallStack(bool optimize)
    {
        const int Cases = 1500;
        using var assets = TestAssets.Create();
        var name = $"BrowserNestedSwitch_{optimize}";
        var assembly = optimize
            ? assets.CompileOptimizedSource(name, NestedSource(Cases))
            : assets.CompileSource(name, NestedSource(Cases));

        var result = CompileAsTheBrowserDoes(new CompilerOptions(
            assembly, [assets.CoreLib], "NestedSwitchFixture.EntryPoint", "Run", [],
            Target: WasmTarget.Wasm32, Optimization: optimize ? FinalWasmOptimization.Oz : FinalWasmOptimization.O0));

        Assert.Equal(ExpectedNested(Cases),
            ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, Cases, WasmTarget.Wasm32,
                result.StaticDataEnd));
    }

    // An else-if chain nests a conditional per arm in the structured code, though emission writes it flat.
    [Theory]
    [InlineData(5000, false)]
    [InlineData(5000, true)]
    public void AnElseIfChainOfThousandsOfArmsCompilesOnASmallStack(int arms, bool optimize)
    {
        using var assets = TestAssets.Create();
        var name = $"BrowserElseIf{arms}_{optimize}";
        var assembly = optimize
            ? assets.CompileOptimizedSource(name, ElseIfSource(arms))
            : assets.CompileSource(name, ElseIfSource(arms));

        var result = CompileAsTheBrowserDoes(new CompilerOptions(
            assembly, [assets.CoreLib], "ElseIfFixture.EntryPoint", "Run", [],
            Target: WasmTarget.Wasm32, Optimization: optimize ? FinalWasmOptimization.Oz : FinalWasmOptimization.O0));

        var expected = 0;
        for (var value = 0; value < arms + 5; value++)
        {
            expected += (value < arms ? value * 7 % 101 : -1) * 2 + 1;
        }
        Assert.Equal(expected,
            ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, arms, WasmTarget.Wasm32,
                result.StaticDataEnd));
    }

    // Consecutive using declarations nest a protected region each.
    [Theory]
    [InlineData(150, false)]
    [InlineData(150, true)]
    public void NestedProtectedRegionsCompileOnASmallStack(int depth, bool optimize)
    {
        using var assets = TestAssets.Create();
        var name = $"BrowserNestedUsing{depth}_{optimize}";
        var assembly = optimize
            ? assets.CompileOptimizedSource(name, UsingSource(depth))
            : assets.CompileSource(name, UsingSource(depth));

        var result = CompileAsTheBrowserDoes(new CompilerOptions(
            assembly, [assets.CoreLib], "NestedUsingFixture.EntryPoint", "Run", [],
            Target: WasmTarget.Wasm32, Optimization: optimize ? FinalWasmOptimization.Oz : FinalWasmOptimization.O0));

        // Each disposal, innermost first, doubles the total and adds its level.
        var expected = 0;
        for (var level = depth - 1; level >= 0; level--)
        {
            expected = unchecked(expected * 2 + level);
        }
        Assert.Equal(expected,
            ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 0, WasmTarget.Wasm32,
                result.StaticDataEnd));
    }

    // Conditionals, loops and catching protected regions, each nested inside the one before with code after the
    // inner one, so none of them flattens into a chain.
    [Theory]
    [InlineData(NestingKind.Conditional, 300, false)]
    [InlineData(NestingKind.Conditional, 300, true)]
    [InlineData(NestingKind.Loop, 150, false)]
    [InlineData(NestingKind.Loop, 150, true)]
    [InlineData(NestingKind.Catch, 150, false)]
    [InlineData(NestingKind.Catch, 150, true)]
    public void NestedStatementsCompileOnASmallStack(NestingKind kind, int depth, bool optimize)
    {
        using var assets = TestAssets.Create();
        var name = $"BrowserNested{kind}{depth}_{optimize}";
        var source = NestedStatementSource(kind, depth);
        var assembly = optimize ? assets.CompileOptimizedSource(name, source) : assets.CompileSource(name, source);
        var result = CompileAsTheBrowserDoes(new CompilerOptions(
            assembly, [assets.CoreLib], "NestedStatementFixture.EntryPoint", "Run", [],
            Target: WasmTarget.Wasm32, Optimization: optimize ? FinalWasmOptimization.Oz : FinalWasmOptimization.O0));
        Assert.Equal(ExpectedNestedStatements(kind, depth),
            ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, depth, WasmTarget.Wasm32,
                result.StaticDataEnd));
    }

    public enum NestingKind
    {
        Conditional,
        Loop,
        Catch,
    }

    // Run(depth) totals Nest(value) for values from -1 to depth + 1. Nest enters level L (code on the way in), the
    // level inside it, then runs the code on the way out:
    // - Conditional: enters while value > L; in: sum = sum * 3 + L; out: sum ^= L.
    // - Loop: a loop that runs once when bit L % 8 of value is set, else not at all; in: sum = sum * 5 + L; out: sum ^= L.
    // - Catch: every level; in: sum = sum * 3 + L; out: throws when value == L, caught by the level's own catch, which
    //   runs sum = sum * 7 + L, else sum += 1.
    private static string NestedStatementSource(NestingKind kind, int depth)
    {
        var source = new StringBuilder("""
            namespace NestedStatementFixture;
            public static class EntryPoint
            {
                public static int Run(int depth)
                {
                    var total = 0;
                    for (var value = -1; value <= depth + 1; value++)
                    {
                        total = unchecked(total * 31 + Nest(value));
                    }
                    return total;
                }

                private static int Nest(int value)
                {
                    var sum = 0;

            """);
        for (var level = 0; level < depth; level++)
        {
            source.AppendLine(kind switch
            {
                NestingKind.Conditional => string.Create(CultureInfo.InvariantCulture,
                    $"        if (value > {level}) {{ sum = unchecked(sum * 3 + {level});"),
                NestingKind.Loop => string.Create(CultureInfo.InvariantCulture,
                    $"        for (var i{level} = 0; i{level} < ((value >> {level % 8}) & 1); i{level}++) {{ sum = unchecked(sum * 5 + {level});"),
                _ => string.Create(CultureInfo.InvariantCulture,
                    $"        try {{ sum = unchecked(sum * 3 + {level});"),
            });
        }
        for (var level = depth - 1; level >= 0; level--)
        {
            source.AppendLine(kind switch
            {
                NestingKind.Catch => string.Create(CultureInfo.InvariantCulture,
                    $"        if (value == {level}) throw new System.InvalidOperationException(); sum = unchecked(sum + 1); }} catch (System.InvalidOperationException) {{ sum = unchecked(sum * 7 + {level}); }}"),
                _ => string.Create(CultureInfo.InvariantCulture, $"        sum ^= {level}; }}"),
            });
        }
        source.Append("""
                    return sum;
                }
            }
            """);
        return source.ToString();
    }

    private static int ExpectedNestedStatements(NestingKind kind, int depth)
    {
        var total = 0;
        for (var value = -1; value <= depth + 1; value++)
        {
            total = unchecked(total * 31 + Nest(value));
        }
        return total;

        int Nest(int value)
        {
            var sum = 0;
            var entered = 0;
            while (entered < depth && kind switch
            {
                NestingKind.Conditional => value > entered,
                NestingKind.Loop => ((value >> (entered % 8)) & 1) == 1,
                _ => true,
            })
            {
                sum = unchecked(sum * (kind == NestingKind.Loop ? 5 : 3) + entered);
                entered++;
            }
            for (var level = entered - 1; level >= 0; level--)
            {
                sum = kind != NestingKind.Catch ? sum ^ level
                    : value == level ? unchecked(sum * 7 + level)
                    : unchecked(sum + 1);
            }
            return sum;
        }
    }

    private static string ElseIfSource(int arms)
    {
        var source = new StringBuilder("""
            namespace ElseIfFixture;

            public static class EntryPoint
            {
                public static int Run(int arms)
                {
                    var sum = 0;
                    for (var value = 0; value < arms + 5; value++)
                    {
                        sum += Classify(value);
                    }
                    return sum;
                }

                private static int Classify(int value)
                {
                    int result;
                    if (value == 0) result = 0;

            """);
        for (var arm = 1; arm < arms; arm++)
        {
            source.AppendLine(CultureInfo.InvariantCulture, $"        else if (value == {arm}) result = {arm * 7 % 101};");
        }
        source.Append("""
                    else result = -1;
                    return result * 2 + 1;
                }
            }
            """);
        return source.ToString();
    }

    private static string UsingSource(int depth)
    {
        var source = new StringBuilder("""
            namespace NestedUsingFixture;

            public static class EntryPoint
            {
                private static int s_total;

                public static int Run(int unused)
                {
                    s_total = 0;
                    Nest();
                    return s_total;
                }

                private static void Nest()
                {

            """);
        for (var level = 0; level < depth; level++)
        {
            source.AppendLine(CultureInfo.InvariantCulture, $"        using var d{level} = new Counted({level});");
        }
        source.Append("""
                }

                private sealed class Counted(int level) : System.IDisposable
                {
                    public void Dispose() => s_total = unchecked(s_total * 2 + level);
                }
            }
            """);
        return source.ToString();
    }

    // The compiler as a browser host composes it, with no threads, called on a thread with a small stack.
    private static CompilationResult CompileAsTheBrowserDoes(CompilerOptions options)
    {
        var registrations = new ServiceCollection().AddNetWasmCompiler();
        registrations.Replace(ServiceDescriptor.Singleton(new CompilerParallelism(1, ThreadsAvailable: false)));
        using var services = registrations.BuildServiceProvider();
        var compiler = services.GetRequiredService<INetWasmCompiler>();
        CompilationResult? result = null;
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                result = compiler.Compile(options);
            }
            catch (Exception exception)
            {
                failure = ExceptionDispatchInfo.Capture(exception);
            }
        }, StackSize);
        thread.Start();
        thread.Join();
        failure?.Throw();
        return result ?? throw new InvalidOperationException("The compile returned no result.");
    }

    private static int ExpectedSwitch(int cases)
    {
        var sum = 0;
        for (var value = -2; value < cases + 3; value++)
        {
            sum = unchecked(sum * 31 + Classify(value));
        }
        return sum;

        int Classify(int value) => value >= 0 && value < cases ? value * 7 % 101 + value / 3 : -1;
    }

    private static string SwitchSource(int cases)
    {
        var source = new StringBuilder("""
            namespace DeepSwitchFixture;

            public static class EntryPoint
            {
                public static int Run(int cases)
                {
                    var sum = 0;
                    for (var value = -2; value < cases + 3; value++)
                    {
                        sum = unchecked(sum * 31 + Classify(value));
                    }
                    return sum;
                }

                private static int Classify(int value)
                {
                    int result;
                    switch (value)
                    {

            """);
        for (var value = 0; value < cases; value++)
        {
            source.AppendLine(CultureInfo.InvariantCulture,
                $"            case {value}: result = {value * 7 % 101} + value / 3; break;");
        }
        source.Append("""
                        default: result = -1; break;
                    }
                    return result;
                }
            }
            """);
        return source.ToString();
    }

    private static int ExpectedNested(int cases)
    {
        var total = 0;
        for (var round = 0; round < 3; round++)
        {
            var finallies = 0;
            try
            {
                for (var value = -1; value <= cases; value++)
                {
                    total = unchecked(total * 17 + Pick(value, round));
                }
            }
            finally
            {
                finallies++;
            }
            total += finallies;
        }
        return total;

        static int Pick(int value, int round) => value switch
        {
            0 => round switch { 0 => 5, 1 => 6, _ => 7 },
            _ when value > 0 && value < 1500 => value * 3 % 89 - round,
            _ => -round,
        };
    }

    private static string NestedSource(int cases)
    {
        var source = new StringBuilder("""
            namespace NestedSwitchFixture;

            public static class EntryPoint
            {
                public static int Run(int cases)
                {
                    var total = 0;
                    for (var round = 0; round < 3; round++)
                    {
                        var finallies = 0;
                        try
                        {
                            for (var value = -1; value <= cases; value++)
                            {
                                int picked;
                                switch (value)
                                {
                                    case 0:
                                        switch (round)
                                        {
                                            case 0: picked = 5; break;
                                            case 1: picked = 6; break;
                                            default: picked = 7; break;
                                        }
                                        break;

            """);
        for (var value = 1; value < cases; value++)
        {
            source.AppendLine(CultureInfo.InvariantCulture,
                $"                        case {value}: picked = {value * 3 % 89} - round; break;");
        }
        source.Append("""
                                    default: picked = -round; break;
                                }
                                total = unchecked(total * 17 + picked);
                            }
                        }
                        finally
                        {
                            finallies++;
                        }
                        total += finallies;
                    }
                    return total;
                }
            }
            """);
        return source.ToString();
    }
}
