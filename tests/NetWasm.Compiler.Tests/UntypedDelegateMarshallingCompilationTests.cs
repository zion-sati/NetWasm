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

// A Marshal overload that takes a plain Delegate or a Type throws, since no delegate type is known to compile its conversion for,
// and the build warns NW1029 for the method that calls it; the overloads that name the type, and methods the program never
// reaches, are not reported.
public sealed class UntypedDelegateMarshallingCompilationTests
{
    private const string Source = """
        using System;
        using System.Runtime.InteropServices;

        namespace UntypedDelegates;

        public delegate int Callback(int value);

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                Callback callback = value => value + input;
                var result = 1;
                try { Untyped(callback); }
                catch (PlatformNotSupportedException) { result += 10; }
                try { ByType(typeof(Callback)); }
                catch (PlatformNotSupportedException) { result += 100; }
                return result;
            }

            public static int Typed(int input)
            {
                Callback callback = value => value + input;
                return Marshal.GetFunctionPointerForDelegate(callback) != IntPtr.Zero ? 1 : 0;
            }

            private static IntPtr Untyped(Delegate callback) => Marshal.GetFunctionPointerForDelegate(callback);

            private static Delegate ByType(Type type) => Marshal.GetDelegateForFunctionPointer((IntPtr)1, type);

            public static IntPtr NeverCalled(Delegate callback) => Marshal.GetFunctionPointerForDelegate(callback);
        }
        """;

    [Theory]
    [InlineData(FinalWasmOptimization.O0, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.Oz, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm64)]
    public void AReachedUntypedConversionWarnsAndThrows(FinalWasmOptimization optimization, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource("UntypedDelegates", Source);
        var logs = new CapturingLoggerProvider();

        var result = Compile(new CompilerOptions(assembly, [assets.CoreLib], "UntypedDelegates.EntryPoint", "Run", [],
            Optimization: optimization, Target: target), logs);

        Assert.All(logs.Entries, static entry => Assert.Equal("NW1029", entry.Id.Name));
        Assert.Equal(2, logs.Entries.Count);
        Assert.Single(logs.Entries, static entry => entry.Message.Contains("Marshal.GetDelegateForFunctionPointer ", StringComparison.Ordinal));
        Assert.Single(logs.Entries, static entry => entry.Message.Contains("Marshal.GetFunctionPointerForDelegate ", StringComparison.Ordinal));
        Assert.All(logs.Entries, static entry => Assert.DoesNotContain("NeverCalled", entry.Message, StringComparison.Ordinal));
        Assert.Equal(111, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 0, target,
            result.StaticDataEnd));
    }

    [Fact]
    public void TheOverloadThatNamesTheTypeIsNotReported()
    {
        using var assets = TestAssets.Create();
        var logs = new CapturingLoggerProvider();

        Compile(new CompilerOptions(assets.CompileSource("UntypedDelegates", Source), [assets.CoreLib], "UntypedDelegates.EntryPoint", "Typed", [],
            Optimization: FinalWasmOptimization.Oz), logs);

        Assert.Empty(logs.Entries);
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
