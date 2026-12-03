// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests;

// The generic cycle cutoff against desktop .NET 11 and Native AOT. Desktop's JIT compiles any instantiation when it is
// first called; Native AOT stops generic recursion at build time and throws TypeLoadException at the call that would
// nest a type more than four times, warning IL3054. Growth along one axis runs here whatever it runs on Native AOT:
// through a class or a struct it runs four levels deep (Native AOT: four through a class, three through a struct), and
// only the call past them throws TypeLoadException, which NW1021 reports at build time. Growth along two axes at depth
// four is the known difference: its 30 grown instances pass the 16 a method keeps, so it throws where Native AOT runs
// it; keeping more would multiply PLINQ's binary operators. What NetWasm runs where Native AOT does not stays: a deep
// instantiation the code writes out (also reached through an attribute answered after the flow), and PLINQ's Join over
// int, which Native AOT's compiler does not finish.
public sealed class GenericRecursionCompilationTests
{
    private const string Source = """
        using System;
        using System.Linq;
        using System.Runtime.CompilerServices;
        namespace GenericRecursion;
        public sealed class Box<T> { }
        public struct SBox<T> { public T Value; }
        public sealed class Left<T> { }
        public sealed class Right<T> { }
        public static class Growth
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Class<T>(int depth) => depth <= 0 ? 0 : 1 + Class<Box<T>>(depth - 1);
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Struct<T>(int depth) => depth <= 0 ? 0 : 1 + Struct<SBox<T>>(depth - 1);
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Two<T>(int depth) => depth <= 0 ? 1 : Two<Left<T>>(depth - 1) + Two<Right<T>>(depth - 1);
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int WrittenOut(int depth) => Struct<SBox<SBox<SBox<SBox<SBox<SBox<int>>>>>>>(depth);
        }
        [AttributeUsage(AttributeTargets.Class)]
        public sealed class DeepAttribute : Attribute
        {
            public DeepAttribute() => Value = Growth.Struct<SBox<SBox<SBox<SBox<SBox<SBox<int>>>>>>>(1);
            public int Value { get; }
        }
        [Deep]
        public sealed class Marked { }
        [Deep]
        public sealed class AlsoMarked { }
        public static class EntryPoint
        {
            public static int Run(int input)
            {
                var depth = input % 100;
                try
                {
                    return (input / 100) switch
                    {
                        1 => Growth.Class<int>(depth),
                        2 => Growth.Struct<int>(depth),
                        3 => Growth.Two<int>(depth),
                        4 => Growth.WrittenOut(depth),
                        5 => Attribute(depth > 0 ? new Marked() : new AlsoMarked()),
                        6 => Enumerable.Range(0, 100).ToArray().AsParallel()
                            .Join(Enumerable.Range(0, 100).ToArray().AsParallel(), x => x, y => y, (x, y) => x + y).Sum(),
                        _ => Enumerable.Range(0, 100).ToArray().AsParallel().OrderBy(x => -x).ThenBy(x => x)
                            .ThenBy(x => x % 3).Take(1).ToArray()[0],
                    };
                }
                catch (TypeLoadException)
                {
                    return -1;
                }
                catch (NotSupportedException)
                {
                    return -2;
                }
                catch (InvalidCastException)
                {
                    return -3;
                }
                catch (NullReferenceException)
                {
                    return -4;
                }
                catch (Exception)
                {
                    return -5;
                }
            }

            private static int Attribute(object marked) =>
                ((DeepAttribute)marked.GetType().GetCustomAttributes(typeof(DeepAttribute), false)[0]).Value;
        }
        """;

    // Desktop .NET 11's result for each input, except past the cutoff: -1 is TypeLoadException. Native AOT throws on
    // those too, except two-axis growth at depth four (304), the known difference.
    private static readonly (int Input, int Expected)[] Cases =
    [
        (100, 0), (101, 1), (102, 2), (103, 3), (104, 4), (105, -1), (106, -1),
        (200, 0), (201, 1), (202, 2), (203, 3), (204, 4), (205, -1), (206, -1),
        (300, 1), (301, 2), (302, 4), (303, 8), (304, -1),
        (400, 0), (401, 1), (402, 2),
        (501, 1),
        (600, 9900),
        (700, 99),
    ];

    [Theory]
    [InlineData(FinalWasmOptimization.Oz)]
    [InlineData(FinalWasmOptimization.O0)]
    public void ProgramsRunWhateverNativeAotRunsAndWarnWhereTheGrowthIsCut(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource("GenericRecursion", Source);
        var logs = new CapturingLoggerProvider();

        var result = Compile(new CompilerOptions(assembly, [assets.CoreLib], "GenericRecursion.EntryPoint", "Run",
            [new("run", "GenericRecursion.EntryPoint", "Run")], Optimization: optimization,
            WitPath: Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0"),
            WitWorld: "netwasm:platform/platform@1.0.0"), logs);

        var actual = Cases.Select(@case => (@case.Input, Actual: ExecuteWithStandardWasiNode(result.ApplicationModule,
            assets.Directory, @case.Input, WasmTarget.Wasm32, result.StaticDataEnd))).ToArray();
        Assert.Equal(string.Join(", ", Cases.Select(static @case => $"{@case.Input}: {@case.Expected}")),
            string.Join(", ", actual.Select(static @case => $"{@case.Input}: {@case.Actual}")));
        var warnings = logs.Entries.Where(static entry => entry.Id.Name == "NW1021").Select(static entry => entry.Message)
            .ToArray();
        Assert.Contains(warnings, static warning => warning.Contains("Class<", StringComparison.Ordinal));
        Assert.Contains(warnings, static warning => warning.Contains("Struct<", StringComparison.Ordinal));
        Assert.All(warnings, static warning => Assert.Contains("was aborted due to generic recursion", warning,
            StringComparison.Ordinal));
    }

    private static CompilationResult Compile(CompilerOptions options, CapturingLoggerProvider logs)
    {
        options = options with
        {
            ReferencePaths = [.. TestAssets.WithFrameworkReferences(options.EntryAssemblyPath, options.ReferencePaths)],
        };
        using var services = new ServiceCollection()
            .AddNetWasmCompiler()
            .AddSingleton<ILoggerProvider>(logs)
            .BuildServiceProvider();
        return services.GetRequiredService<INetWasmCompiler>().Compile(options);
    }

    private sealed class CapturingLoggerProvider : ILoggerProvider, ILogger
    {
        public ConcurrentQueue<(LogLevel Level, EventId Id, string Message)> Entries { get; } = new();

        public ILogger CreateLogger(string categoryName) => this;
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Warning;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (IsEnabled(logLevel))
                Entries.Enqueue((logLevel, eventId, formatter(state, exception)));
        }
        public void Dispose() { }
    }
}
