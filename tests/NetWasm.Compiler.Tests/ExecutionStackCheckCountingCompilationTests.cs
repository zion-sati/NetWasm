// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// In a JavaScript host the host's answer to a check of the execution stack vouches for levels of methods that check
// it (EngineStack), which the runtime counts: a method that calls a check, or a method that only forwards one, or holds
// one inlined, enters the count in its prologue and leaves it at each return. The checks and their forwarders are
// not counted, and a program without checks, or a component, has none of it.
public sealed class ExecutionStackCheckCountingCompilationTests
{
    private static readonly string[] DepthImports =
        ["stack_check_depth_enter", "stack_check_depth_leave", "stack_check_depth_rise", "stack_check_depth_anchor"];

    [Theory]
    [InlineData(WasmTarget.Wasm32, false)]
    [InlineData(WasmTarget.Wasm64, false)]
    [InlineData(WasmTarget.Wasm32, true)]
    [InlineData(WasmTarget.Wasm64, true)]
    public void OnlyMethodsThatCheckAreCountedAndDeepRecursionIsRefused(WasmTarget target, bool optimize)
    {
        using var assets = TestAssets.Create();
        var assembly = optimize
            ? assets.CompileOptimizedSource("StackCheckCounting", Source)
            : assets.CompileSource("StackCheckCounting", Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Target: target));

        var imports = WasmModuleInspection.ReadFunctionImportNames(result.ApplicationModule);
        Assert.All(DepthImports, name => Assert.Contains(name, imports));
        Assert.Contains(NetWasmRuntimeFeatureIds.StackCheckDepth, result.RuntimeFeatures);
        var printed = Print(assets, result.ApplicationModule);
        // A method that calls a check, one that calls a forwarder, and one a check was inlined into are counted.
        foreach (var counted in new[] { "EntryPoint::Recurse", "EntryPoint::Walk", "EntryPoint::Outer", "Tree::Depth" })
        {
            var function = Function(printed, counted);
            Assert.Equal(1, Calls(function, "stack_check_depth_enter"));
            Assert.True(Calls(function, "stack_check_depth_leave") >= 1, $"{counted} leaves no count.");
        }
        // A forwarder runs in its caller's level, and a method that checks nothing is not counted.
        foreach (var uncounted in new[] { "EntryPoint::Forward", "EntryPoint::Plain" })
        {
            Assert.DoesNotContain("stack_check_depth", Function(printed, uncounted), StringComparison.Ordinal);
        }
        Assert.Equal(42, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 0, target,
            result.StaticDataEnd));
    }

    // A host's answer is not trusted past the host's largest grant: an answer of over a billion levels, whose expiry
    // would overflow, vouches for 256, and the next check past them asks again. A negative answer refuses.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnAnswerPastTheLargestGrantVouchesForTheLargestGrant(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("StackCheckAnswerRange", """
            using System.Runtime.CompilerServices;
            public static class EntryPoint
            {
                private static int depth;

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void Recurse()
                {
                    RuntimeHelpers.EnsureSufficientExecutionStack();
                    depth++;
                    Recurse();
                }

                public static int Run(int input)
                {
                    try
                    {
                        Recurse();
                    }
                    catch (System.InsufficientExecutionStackException)
                    {
                    }
                    return depth * 10 + (RuntimeHelpers.TryEnsureSufficientExecutionStack() ? 1 : 0);
                }
            }
            """);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Target: target));

        // 0x4000_0100 levels times four checks each wraps to 1,024 checks: unclamped, 1,025 levels would pass.
        Assert.Equal(2570, ExecuteWithStackHeadroomAnswers(result.ApplicationModule, assets.Directory, target,
            result.StaticDataEnd, [0x4000_0100, -7]));
    }

    // A program that checks no stack links nothing of the count, so its module is what it was before the count.
    [Fact]
    public void AProgramWithoutChecksHasNoCount()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("StackCheckFree", """
            public static class EntryPoint
            {
                private static int Sum(int value) => value <= 0 ? 0 : value + Sum(value - 1);
                public static int Run(int input) => Sum(input + 8) - 36 + 42;
            }
            """);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", []));

        var imports = WasmModuleInspection.ReadFunctionImportNames(result.ApplicationModule);
        Assert.All(DepthImports, name => Assert.DoesNotContain(name, imports));
        Assert.DoesNotContain(NetWasmRuntimeFeatureIds.StackCheckDepth, result.RuntimeFeatures);
        Assert.Equal(42, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 0, WasmTarget.Wasm32,
            result.StaticDataEnd));
    }

    // A component has no JavaScript host to ask: its checks pass, and nothing is counted.
    [Fact]
    public void AComponentCountsNothing()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("StackCheckComponent", """
            using System.Runtime.CompilerServices;
            namespace StackCheckComponent;
            public static class EntryPoint
            {
                private static int Recurse(int depth)
                {
                    RuntimeHelpers.EnsureSufficientExecutionStack();
                    return depth == 0 ? 0 : Recurse(depth - 1) + 1;
                }
                public static int Run(int input) => RuntimeHelpers.TryEnsureSufficientExecutionStack()
                    ? Recurse(input + 42)
                    : -1;
            }
            """);
        var result = NetWasmCompiler.Compile(new(assembly, [assets.CoreLib], "StackCheckComponent.EntryPoint", "Run",
            [new("run", "StackCheckComponent.EntryPoint", "Run")],
            WitPath: Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0"),
            WitWorld: "netwasm:platform/platform@1.0.0"));

        var imports = WasmModuleInspection.ReadFunctionImportNames(result.ApplicationModule);
        Assert.All(DepthImports, name => Assert.DoesNotContain(name, imports));
        Assert.DoesNotContain(NetWasmRuntimeFeatureIds.StackCheckDepth, result.RuntimeFeatures);
        Assert.Equal(42, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 0, WasmTarget.Wasm32,
            result.StaticDataEnd));
    }

    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;

        public sealed class Tree
        {
            public Tree? Left;
            public Tree? Right;

            // An instance method that checks through the forwarder, as Regex's parser does.
            public int Depth()
            {
                if (!EntryPoint.Forward()) throw new InsufficientExecutionStackException();
                return 1 + Math.Max(Left?.Depth() ?? 0, Right?.Depth() ?? 0);
            }
        }

        public static class EntryPoint
        {
            private static int depth;

            // Only forwards the check, as Regex's StackHelper.TryEnsureSufficientExecutionStack does.
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static bool Forward() => RuntimeHelpers.TryEnsureSufficientExecutionStack();

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Recurse()
            {
                RuntimeHelpers.EnsureSufficientExecutionStack();
                depth++;
                Recurse();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Walk(int levels) => !Forward() ? -1 : levels == 0 ? 0 : Walk(levels - 1) + 1;

            // Copied into Outer, its check runs in Outer's frame.
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static void Checked()
            {
                RuntimeHelpers.EnsureSufficientExecutionStack();
                depth++;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Outer()
            {
                Checked();
                Outer();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Plain(int value) => value <= 0 ? 0 : Plain(value - 1) + 1;

            private static int Refused(Action recurse)
            {
                depth = 0;
                try
                {
                    recurse();
                    return -1;
                }
                catch (InsufficientExecutionStackException)
                {
                    return depth;
                }
            }

            public static int Run(int input)
            {
                // Refused while the engine's stack still has room, so the exception can be caught: again after an
                // exception skipped every level's leave, the count only rising by those levels.
                for (var round = 0; round < 3; round++)
                {
                    if (Refused(Recurse) < 1000) return -2;
                    if (Refused(Outer) < 1000) return -3;
                }
                // Shallow levels pass, the same answer vouching for many of them, and a walk deeper than one answer
                // vouches for asks again.
                for (var round = 0; round < 10000; round++)
                {
                    if (Walk(5) != 5) return -4;
                }
                if (Walk(2000) != 2000) return -5;
                Tree tree = new();
                for (var level = 0; level < 300; level++) tree = new() { Left = tree };
                if (tree.Depth() != 301) return -6;
                return Plain(input + 42) + (RuntimeHelpers.TryEnsureSufficientExecutionStack() ? 0 : -100);
            }
        }
        """;

    private static string Print(TestAssets assets, byte[] module)
    {
        var path = Path.Combine(assets.Directory, "application.wasm");
        File.WriteAllBytes(path, module);
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        var printed = services.GetRequiredService<IWasmTools>().Run("print", path);
        Assert.True(printed.ExitCode == 0, printed.StandardError);
        return printed.StandardOutput;
    }

    private static string Function(string printed, string name)
    {
        var function = Regex.Match(printed,
            $@"\(func \${Regex.Escape(name)}\b.*?(?=\n  \(func |\n  \(type |\z)", RegexOptions.Singleline);
        Assert.True(function.Success, $"{name} was not emitted.");
        return function.Value;
    }

    private static int Calls(string function, string import) =>
        Regex.Count(function, $@"call \$\S*{Regex.Escape(import)}\b");
}
