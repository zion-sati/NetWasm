// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// An UnsafeAccessor whose shape .NET leaves undefined (an UnsafeAccessorTypeAttribute byref receiver of a class, or an
// in receiver of a value type for a field) compiles, as desktop loads it: calling it throws
// PlatformNotSupportedException where desktop .NET 11 reads or writes the wrong memory or crashes, and the build warns
// NW1025 for each one reached. One the program carries but never calls costs nothing and is not reported, and a
// class receiver passed by value binds. The warning survives optimization: the throwing body is never inlined away.
public sealed class UndefinedUnsafeAccessorCompilationTests
{
    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;

        namespace UndefinedAccessors;

        public sealed class Target
        {
            private int _id = 77;
            private int Self() => _id;
        }

        public struct Value
        {
            public int V;
        }

        public static class Accessors
        {
            [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "Self")]
            public static extern int ClassByRef([UnsafeAccessorType("UndefinedAccessors.Target&")] ref object target);

            [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_id")]
            public static extern ref int ClassFieldIn([UnsafeAccessorType("UndefinedAccessors.Target&")] in object target);

            [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "V")]
            public static extern ref int ValueFieldIn([UnsafeAccessorType("UndefinedAccessors.Value&")] in object value);

            [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "Self")]
            public static extern int NeverCalled([UnsafeAccessorType("UndefinedAccessors.Target&")] ref object target);

            [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "Self")]
            public static extern int ByValue([UnsafeAccessorType("UndefinedAccessors.Target")] object target);
        }

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                var result = Accessors.ByValue(new Target()) == 77 ? 1 : 0;
                object target = new Target();
                object value = new Value { V = 7 };
                try { result = result * 10 + 9 + Accessors.ClassByRef(ref target) * 0; }
                catch (PlatformNotSupportedException) { result = result * 10 + 2; }
                try { result = result * 10 + 9 + Accessors.ClassFieldIn(in target) * 0; }
                catch (PlatformNotSupportedException) { result = result * 10 + 2; }
                try { result = result * 10 + 9 + Accessors.ValueFieldIn(in value) * 0; }
                catch (PlatformNotSupportedException) { result = result * 10 + 2; }
                return result * 10 + (target is Target && value is Value { V: 7 } ? 1 : 0);
            }
        }
        """;

    [Theory]
    [InlineData(FinalWasmOptimization.O0, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.Oz, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm64)]
    public void AReachedUndefinedAccessorWarnsAndThrowsWhenCalled(FinalWasmOptimization optimization, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource("UndefinedAccessors", Source);
        var logs = new CapturingLoggerProvider();

        var result = Compile(new CompilerOptions(assembly, [assets.CoreLib], "UndefinedAccessors.EntryPoint", "Run", [],
            Optimization: optimization, Target: target), logs);

        var warnings = logs.Entries.Where(static entry => entry.Level == LogLevel.Warning).ToArray();
        Assert.All(warnings, static warning => Assert.Equal("NW1025", warning.Id.Name));
        Assert.Equal(3, warnings.Length);
        Assert.Single(warnings, static warning => warning.Message.Contains("ClassByRef", StringComparison.Ordinal) &&
            warning.Message.Contains("byref receiver of a class", StringComparison.Ordinal));
        Assert.Single(warnings, static warning => warning.Message.Contains("ClassFieldIn", StringComparison.Ordinal) &&
            warning.Message.Contains("byref receiver of a class", StringComparison.Ordinal));
        Assert.Single(warnings, static warning => warning.Message.Contains("ValueFieldIn", StringComparison.Ordinal) &&
            warning.Message.Contains("in receiver of a value type", StringComparison.Ordinal));
        Assert.All(warnings, static warning => Assert.Contains("PlatformNotSupportedException", warning.Message,
            StringComparison.Ordinal));
        Assert.DoesNotContain(warnings, static warning => warning.Message.Contains("NeverCalled", StringComparison.Ordinal));
        // The by-value accessor binds (1), each undefined one throws at the call (2) and the caller's objects are
        // untouched (1).
        Assert.Equal(12221, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 0, target,
            result.StaticDataEnd));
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
