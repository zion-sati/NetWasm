// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Concurrent;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.Extensions.Logging;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Units;

// A build tells the warnings a clean build of the same sources tells, also when it is served from the last compile.
public sealed class ServedWarningTests
{
    private const string Source = """
        using System;
        using System.Reflection;
        using System.Runtime.InteropServices;

        public static class EntryPoint
        {
            private delegate int Step(int value);

            public static int Run(int input) =>
                Plain(input) + (input > 100 ? Count(typeof(EntryPoint)) + (int)Pointer(new Step(Plain)) : 0);

            private static int Plain(int input) => input * 3;

            private static int Count(MemberInfo member) => member.GetCustomAttributes(true).Length;

            private static nint Pointer(Delegate step) => Marshal.GetFunctionPointerForDelegate(step);
        }
        """;

    // The kept warnings hold for an edit of another method. An edited method that has one, had one or gets one is analyzed with
    // the whole program.
    [Theory]
    [InlineData("input * 3", "input * 4", true, 2)]
    [InlineData("(true).Length", "(true).Length + 1", false, 2)]
    [InlineData("member.GetCustomAttributes(true).Length", "member.Name.Length", false, 1)]
    [InlineData("=> Marshal.GetFunctionPointerForDelegate(step)", "=> 1", false, 1)]
    [InlineData("=> input * 3", "=> input > 200 ? typeof(string).BaseType!.GetMethods()[0].GetCustomAttributes(true).Length : input * 3", false, 3)]
    [InlineData("=> input * 3", "=> input > 200 ? (int)Marshal.GetFunctionPointerForDelegate((Delegate)new Step(Plain)) : input * 3", false, 3)]
    public void AnEditedBuildTellsWhatACleanBuildDoes(string before, string after, bool served, int warnings)
    {
        using var assets = TestAssets.Create();
        var memory = new UnitStoreMemory();
        var edited = Source.Replace(before, after, StringComparison.Ordinal);
        var first = Compile(assets, memory, Source);
        Assert.Equal(2, first.Warnings.Length);

        var last = Compile(assets, memory, edited);

        Assert.True(served == last.Module.PatchedLastCompile, memory.InputReport("warnings"));
        Assert.Equal(Compile(assets, null, edited).Warnings, last.Warnings);
        Assert.Equal(warnings, last.Warnings.Length);
    }

    // The edit after a served one is told of them too.
    [Fact]
    public void TheWarningsAreKeptFromOneServedBuildToTheNext()
    {
        using var assets = TestAssets.Create();
        var memory = new UnitStoreMemory();
        var first = Compile(assets, memory, Source);
        foreach (var factor in new[] { "4", "5", "3" })
        {
            var next = Compile(assets, memory, Source.Replace("input * 3", $"input * {factor}", StringComparison.Ordinal));

            Assert.True(next.Module.PatchedLastCompile, memory.InputReport("warnings"));
            Assert.Equal(first.Warnings, next.Warnings);
        }
    }

    private static (ModuleCompilationResult Module, string[] Warnings) Compile(TestAssets assets, UnitStoreMemory? memory, string source)
    {
        var logs = new Warnings();
        var options = new CompilerOptions(assets.CompileOptimizedSource("ServedWarnings", source), [assets.CoreLib], "EntryPoint", "Run", [],
            Optimization: FinalWasmOptimization.O0);
        var services = new ServiceCollection().AddNetWasmCompiler().AddSingleton<ILoggerProvider>(logs);
        using var provider = (memory is null ? services : services.UseUnitMemory(memory)).BuildServiceProvider();
        var module = provider.GetRequiredService<INetWasmModuleCompiler>().Compile(memory is null ? options : options with
        {
            IntermediateOutputPath = "warnings",
            CompiledUnits = true,
        });
        return (module, [.. logs.Told]);
    }

    private sealed class Warnings : ILoggerProvider, ILogger
    {
        public ConcurrentQueue<string> Told { get; } = new();

        public ILogger CreateLogger(string categoryName) => this;
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => logLevel == LogLevel.Warning;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Warning) Told.Enqueue($"{eventId.Name}: {formatter(state, exception)}");
        }
        public void Dispose() { }
    }
}
